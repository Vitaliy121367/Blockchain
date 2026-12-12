using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Blockchain.Models;

namespace Blockchain.Service
{
    public class P2pService
    {
        private readonly BlockChain _blockChain;
        private readonly TcpListener _listener;
        private readonly List<(string ip, string port)> _peers;
        private readonly int _port;

        public P2pService(BlockChain blockChain, int port)
        {
            _blockChain = blockChain;
            _port = port;
            _listener = new TcpListener(IPAddress.Any, port);
            _peers = new List<(string ip, string port)>();
        }

        public void AddPeer(string ip, string port)
        {
            _peers.Add((ip, port));
        }

        public async Task SendBroadcastAsync<T>(string type, T data)
        {
            foreach (var peer in _peers)
            {
                await SendMessageAsync(type, data, peer.ip, int.Parse(peer.port));
            }
        }

        private void ProcessMessage(NetworkMessage networkMessage)
        {
            switch (networkMessage.Type)
            {
                case "Block":
                    HandleBlock(networkMessage.Data);
                    break;
                case "Transaction":
                    HandleTransaction(networkMessage.Data);
                    break;
                default:
                    Console.WriteLine($"Error Type {networkMessage.Type}");
                    break;
            }
        }

        public async Task SendMessageAsync<T>(string type, T data, string ipAddress, int port)
        {
            var message = new NetworkMessage
            {
                Type = type,
                Data = JsonSerializer.SerializeToElement(data)
            };
            var jsonData = JsonSerializer.Serialize(message);
            var bytesToSend = Encoding.UTF8.GetBytes(jsonData);
            using (var client = new TcpClient())
            {
                await client.ConnectAsync(ipAddress, port);
                using (var networkStream = client.GetStream())
                {
                    await networkStream.WriteAsync(bytesToSend, 0, bytesToSend.Length);
                }
            }
        }

        public async Task SendBlockAsync(Block block, string ipAddress, int port)
        {
            using (var client = new TcpClient())
            {
                await client.ConnectAsync(ipAddress, port);
                using (var stream = client.GetStream())
                {
                    var blockData = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(block));
                    await stream.WriteAsync(blockData, 0, blockData.Length);
                }
            }
        }

        private async Task ListenAsync()
        {
            while (true)
            {
                var client = await _listener.AcceptTcpClientAsync();
                var stream = new StreamReader(client.GetStream());

                var jsonData = await stream.ReadToEndAsync();

                if(jsonData != null && jsonData.Length > 0)
                {
                    var message = JsonSerializer.Deserialize<NetworkMessage>(jsonData);
                    if (message != null)
                    {
                        ProcessMessage(message);
                    }
                }
            }
        }

        private void HandleBlock(JsonElement jsonElement)
        {
            var block = jsonElement.Deserialize<Block>();
            if (block != null)
            {
                lock (_blockChain)
                {
                    _blockChain.TryAbbBlock(block);
                }
            }
        }
        private void HandleTransaction(JsonElement jsonElement)
        {
            var transaction = jsonElement.Deserialize<Transaction>();
            if (transaction != null)
            {
                lock (_blockChain)
                {
                    _blockChain.AddTransaction(transaction);
                }
            }
        }

        public void StartListening()
        {
            _listener.Start();
            Task.Run(() => ListenAsync());
        }
    }
}
