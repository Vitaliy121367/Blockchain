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
        private readonly int _port;
        private readonly string _selfIp;
        private readonly List<Peer> _peers = new();
        private readonly object _peersLock = new();
        private readonly SemaphoreSlim _syncLock = new(1, 1);

        public P2pService(BlockChain blockChain, int port, string selfIp = "127.0.0.1")
        {
            _blockChain = blockChain;
            _port = port;
            _selfIp = selfIp;
            _listener = new TcpListener(IPAddress.Any, port);
        }

        public List<Peer> GetPeers()
        {
            lock (_peersLock)
                return _peers.ToList();
        }

        public void AddPeer(string ip, string port)
        {
            if (!IPAddress.TryParse(ip, out var address) ||
                !int.TryParse(port, out int parsedPort) ||
                parsedPort < 1 || parsedPort > 65535)
                return;

            if (parsedPort == _port && ip == _selfIp)
                return;

            lock (_peersLock)
            {
                bool exists = _peers.Any(
                    p => p.Port == parsedPort && p.IpAddress == ip);

                if (exists)
                    return;

                _peers.Add(new Peer
                {
                    IpAddress = ip,
                    Port = parsedPort
                });

                Console.WriteLine($"New peer discovered: {ip}:{parsedPort}");
            }
        }

        public void RemovePeer(string ip, int port)
        {
            lock (_peersLock)
                _peers.RemoveAll(
                    p => p.IpAddress == ip && p.Port == port);
        }

        public async Task ConnectToPeerAsync(string ip, int port)
        {
            if (port == _port && ip == _selfIp)
                return;

            AddPeer(ip, port.ToString());
            Console.WriteLine($"Connecting to bootstrap node {ip}:{port}");

            await SendMessageAsync("GET_PEERS", "", ip, port);

            var self = new Peer
            {
                IpAddress = _selfIp,
                Port = _port
            };

            await SendBroadcastAsync("ANNOUNCE_PEER", self);
            await SendMessageAsync("GET_CHAIN", "", ip, port);
            await SendMessageAsync("GET_MEMPOOL", "", ip, port);
        }

        public async Task SynchronizeWithPeersAsync()
        {
            if (!await _syncLock.WaitAsync(0))
            {
                return;
            }

            try
            {
                var peers = GetPeers()
                    .Where(p => !(p.Port == _port && p.IpAddress == _selfIp))
                    .ToList();

                if (peers.Count == 0)
                {
                    return;
                }


                foreach (var peer in peers)
                {
                    await SendMessageAsync("GET_PEERS", "", peer.IpAddress, peer.Port);
                }

                var self = new Peer { IpAddress = _selfIp, Port = _port };
                await SendBroadcastAsync("ANNOUNCE_PEER", self);

                peers = GetPeers()
                    .Where(p => !(p.Port == _port && p.IpAddress == _selfIp))
                    .ToList();

                int before;
                lock (_blockChain)
                    before = _blockChain.Chain.Count;

                foreach (var peer in peers)
                {
                    await SendMessageAsync("GET_CHAIN", "", peer.IpAddress, peer.Port);
                    await SendMessageAsync("GET_MEMPOOL", "", peer.IpAddress, peer.Port);
                }

                int after;
                lock (_blockChain)
                    after = _blockChain.Chain.Count;
            }
            finally
            {
                _syncLock.Release();
            }
        }

        private NetworkMessage? ProcessMessage(NetworkMessage message)
        {
            switch (message.Type)
            {
                case "GET_PEERS":
                    return new NetworkMessage
                    {
                        Type = "PEERS",
                        Data = JsonSerializer.SerializeToElement(GetPeers())
                    };

                case "PEERS":
                    {
                        var peers = message.Data.Deserialize<List<Peer>>();

                        if (peers != null)
                        {
                            foreach (var peer in peers)
                                AddPeer(peer.IpAddress, peer.Port.ToString());
                        }

                        break;
                    }

                case "ANNOUNCE_PEER":
                    {
                        var peer = message.Data.Deserialize<Peer>();

                        if (peer != null)
                            AddPeer(peer.IpAddress, peer.Port.ToString());

                        break;
                    }

                case "GET_CHAIN":
                    {
                        List<Block> chainSnapshot;
                        lock (_blockChain)
                            chainSnapshot = _blockChain.Chain.ToList();

                        return new NetworkMessage
                        {
                            Type = "CHAIN",
                            Data = JsonSerializer.SerializeToElement(chainSnapshot)
                        };
                    }

                case "CHAIN":
                    {
                        var newChain = message.Data.Deserialize<List<Block>>();

                        if (newChain == null)
                        {
                            break;
                        }

                        lock (_blockChain)
                        {
                            bool replaced = _blockChain.TryReplaceChane(newChain);
                        }

                        break;
                    }

                case "GET_MERKLE_PROOF":
                    {
                        string? txId = message.Data.ValueKind == JsonValueKind.String
                            ? message.Data.GetString()
                            : message.Data.TryGetProperty(
                                "transactionId", out var idValue)
                                ? idValue.GetString()
                                : null;

                        var proof = string.IsNullOrWhiteSpace(txId)
                            ? null
                            : _blockChain.GetMerkleProof(txId);

                        return new NetworkMessage
                        {
                            Type = "MERKLE_PROOF",
                            Data = JsonSerializer.SerializeToElement(
                                proof ?? new MerkleProofResponse
                                {
                                    Found = false,
                                    TransactionId = txId,
                                    Message = "Transaction not found in this node's blockchain."
                                })
                        };
                    }

                case "GET_MEMPOOL":
                    {
                        List<Transaction> mempoolSnapshot;
                        lock (_blockChain)
                            mempoolSnapshot = _blockChain.Mempool.Pending.ToList();

                        return new NetworkMessage
                        {
                            Type = "MEMPOOL",
                            Data = JsonSerializer.SerializeToElement(mempoolSnapshot)
                        };
                    }

                case "MEMPOOL":
                    {
                        var transactions =
                            message.Data.Deserialize<List<Transaction>>();

                        if (transactions != null)
                        {
                            foreach (var transaction in transactions)
                            {
                                lock (_blockChain)
                                    _blockChain.AddTransaction(transaction);
                            }
                        }

                        break;
                    }

                case "Block":
                    {
                        var block = message.Data.Deserialize<Block>();

                        if (block != null)
                        {
                            lock (_blockChain)
                                _blockChain.TryAbbBlock(block);
                        }

                        break;
                    }

                case "Transaction":
                    {
                        var transaction = message.Data.Deserialize<Transaction>();

                        if (transaction != null)
                        {
                            lock (_blockChain)
                                _blockChain.AddTransaction(transaction);
                        }

                        break;
                    }

                default:
                    Console.WriteLine($"Unknown message: {message.Type}");
                    break;
            }

            return null;
        }

        public async Task<MerkleProofResponse?> RequestMerkleProofAsync(
            string txId,
            string ipAddress,
            int port)
        {
            try
            {
                var request = new NetworkMessage
                {
                    Type = "GET_MERKLE_PROOF",
                    Data = JsonSerializer.SerializeToElement(txId)
                };

                byte[] bytes = Encoding.UTF8.GetBytes(
                    JsonSerializer.Serialize(request));

                using var client = new TcpClient();

                using var timeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(8));

                await client.ConnectAsync(ipAddress, port, timeout.Token);

                using var stream = client.GetStream();

                await stream.WriteAsync(bytes, timeout.Token);

                client.Client.Shutdown(SocketShutdown.Send);

                using var reader = new StreamReader(stream);

                string json = await reader.ReadToEndAsync(timeout.Token);

                if (string.IsNullOrWhiteSpace(json))
                    return null;

                var response = JsonSerializer.Deserialize<NetworkMessage>(json);

                if (response?.Type != "MERKLE_PROOF")
                    return null;

                return response.Data.Deserialize<MerkleProofResponse>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Could not request Merkle proof from {ipAddress}:{port}: {ex.Message}");

                return null;
            }
        }

        public async Task SendMessageAsync<T>(
            string type,
            T data,
            string ipAddress,
            int port)
        {
            try
            {
                var message = new NetworkMessage
                {
                    Type = type,
                    Data = JsonSerializer.SerializeToElement(data)
                };

                string json = JsonSerializer.Serialize(message);
                byte[] bytes = Encoding.UTF8.GetBytes(json);

                using var client = new TcpClient();

                using var timeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(5));

                await client.ConnectAsync(ipAddress, port, timeout.Token);

                using var stream = client.GetStream();

                await stream.WriteAsync(bytes, timeout.Token);

                client.Client.Shutdown(SocketShutdown.Send);

                using var reader = new StreamReader(stream);

                string responseJson = await reader.ReadToEndAsync(timeout.Token);

                if (!string.IsNullOrWhiteSpace(responseJson))
                {
                    var response =
                        JsonSerializer.Deserialize<NetworkMessage>(responseJson);

                    if (response != null)
                        ProcessMessage(response);
                }
            }
            catch (Exception ex)
            {
            }
        }

        public async Task SendBroadcastAsync<T>(string type, T data)
        {
            var peers = GetPeers();

            foreach (var peer in peers)
                await SendMessageAsync(
                    type, data, peer.IpAddress, peer.Port);
        }

        private async Task ListenAsync()
        {
            while (true)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync();

                    _ = Task.Run(async () =>
                    {
                        using (client)
                        using (var stream = client.GetStream())
                        using (var reader = new StreamReader(stream))
                        {
                            try
                            {
                                string json = await reader.ReadToEndAsync();

                                if (string.IsNullOrWhiteSpace(json))
                                    return;

                                var message =
                                    JsonSerializer.Deserialize<NetworkMessage>(json);

                                if (message == null)
                                    return;

                                var response = ProcessMessage(message);

                                if (response != null)
                                {
                                    string responseJson =
                                        JsonSerializer.Serialize(response);

                                    using var writer = new StreamWriter(stream);

                                    await writer.WriteAsync(responseJson);
                                    await writer.FlushAsync();
                                }
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"Message processing error: {ex.Message}");
                            }
                        }
                    });
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Listener error: {ex.Message}");
                }
            }
        }

        public void StartListening()
        {
            _listener.Start();

            _ = Task.Run(ListenAsync);
        }
    }
}