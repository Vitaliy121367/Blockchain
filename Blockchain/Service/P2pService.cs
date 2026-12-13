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

        private NetworkMessage? ProcessMessage(NetworkMessage networkMessage)
        {
            switch (networkMessage.Type)
            {
                case "Block":
                    HandleBlock(networkMessage.Data);
                    break;
                case "Transaction":
                    HandleTransaction(networkMessage.Data);
                    break;
                case "GET_CHAIN":
                    return new NetworkMessage()
                    {
                        Type = "CHAIN",
                        Data = JsonSerializer.SerializeToElement(_blockChain.Chain)
                    };
                    break;
                case "CHAIN":
                    var newChain = networkMessage.Data.Deserialize<List<Block>>();
                    if (newChain != null)
                    {
                        lock (_blockChain)
                        {
                            _blockChain.TryReplaceChane(newChain);
                        }
                    }
                    break;
                default:
                    Console.WriteLine($"Error Type {networkMessage.Type}");
                    break;
            }
            return null;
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
                try
                {
                    await client.ConnectAsync(ipAddress, port);
                    var stream = client.GetStream();
                    await stream.WriteAsync(bytesToSend, 0, bytesToSend.Length);
                    client.Client.Shutdown(SocketShutdown.Send);
                    using (var networkReader = new StreamReader(stream))
                    {
                        var responseJson = await networkReader.ReadToEndAsync();
                        if (!string.IsNullOrEmpty(responseJson))
                        {
                            var responseMessage = JsonSerializer.Deserialize<NetworkMessage>(responseJson);
                            if(responseMessage != null)
                            {
                                ProcessMessage(responseMessage);
                            }
                        }
                    }
                }
                catch(Exception ex)
                {
                    Console.WriteLine($"Error sending {ipAddress}:{port} - {ex.Message}");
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

                using (client)
                using (var stream = client.GetStream())
                using (var reader = new StreamReader(stream))
                {
                    var jsonData = await reader.ReadToEndAsync();

                    if (!string.IsNullOrEmpty(jsonData))
                    {
                        var message = JsonSerializer.Deserialize<NetworkMessage>(jsonData);

                        if (message != null)
                        {
                            var response = ProcessMessage(message);

                            if (response != null)
                            {
                                using var writer = new StreamWriter(stream);
                                await writer.WriteAsync(JsonSerializer.Serialize(response));
                                await writer.FlushAsync();
                            }
                        }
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
