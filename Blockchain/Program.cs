using System.Net;
using Blockchain.Models;
using Blockchain.Service;

namespace Blockchain
{
    public class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("===== BLOCKCHAIN NODE =====");
            Console.Write("Enter your port: ");

            if (!int.TryParse(Console.ReadLine(), out int port) || port < 1 || port > 65535)
            {
                Console.WriteLine("Invalid port!");
                return;
            }

            var storage = new NodeStorageService($"node-{port}");
            var blockChainService = await BlockChain.CreateAsync();
            var displayService = new DisplayService();
            var transactionService = new TransactionService();
            var walletService = new WalletService();

            Console.WriteLine("\nRestoring node state...");

            var restored = await storage.LoadAllAsync(blockChainService);
            List<Wallet> wallets = restored.Wallets ?? new List<Wallet>();
            string? activeWalletAddress = restored.ActiveWalletAddress;

            Wallet? activeWallet = wallets.FirstOrDefault(w => w.Address == activeWalletAddress);

            if (wallets.Count == 0)
            {
                Console.WriteLine("No wallets found. Creating default wallet...");

                var wallet = walletService.CreateWallet("Wallet 1");
                wallets.Add(wallet);
                activeWallet = wallet;
                activeWalletAddress = wallet.Address;

                await storage.SaveWalletsAsync(wallets);
                await storage.SaveActiveWalletAsync(activeWalletAddress);
            }
            else if (activeWallet == null)
            {
                activeWallet = wallets[0];
                activeWalletAddress = activeWallet.Address;
                await storage.SaveActiveWalletAsync(activeWalletAddress);
            }

            Console.WriteLine("\n===== NODE STATE =====");
            Console.WriteLine($"Blockchain blocks: {blockChainService.Chain.Count}");
            Console.WriteLine($"Restored wallets: {wallets.Count}");
            Console.WriteLine($"Active wallet: {activeWallet?.Address ?? "None"}");

            Console.Write("This node's reachable IP (Enter = 127.0.0.1): ");
            string? selfIpInput = Console.ReadLine();
            string selfIp = string.IsNullOrWhiteSpace(selfIpInput)
                ? "127.0.0.1"
                : selfIpInput.Trim();

            if (!IPAddress.TryParse(selfIp, out _))
            {
                Console.WriteLine("Invalid IP address!");
                return;
            }

            var p2pService = new P2pService(blockChainService, port, selfIp);
            restored.Peers ??= new List<Peer>();

            foreach (var peer in restored.Peers)
            {
                if (peer.Port != port && !string.IsNullOrWhiteSpace(peer.IpAddress))
                    p2pService.AddPeer(peer.IpAddress, peer.Port.ToString());
            }

            Console.Write("\nEnter other node IP (Enter = 127.0.0.1): ");
            string? otherIpInput = Console.ReadLine();
            string otherIp = string.IsNullOrWhiteSpace(otherIpInput)
                ? "127.0.0.1"
                : otherIpInput.Trim();

            Console.Write("Enter other node port (or press Enter to skip): ");
            string? otherPort = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(otherPort))
            {
                if (!IPAddress.TryParse(otherIp, out _) ||
                    !int.TryParse(otherPort, out int peerPort) ||
                    peerPort < 1 || peerPort > 65535 ||
                    (peerPort == port && otherIp == selfIp))
                {
                    Console.WriteLine("Invalid peer IP or port. The peer was not added.");
                }
                else
                {
                    var newPeer = new Peer { IpAddress = otherIp, Port = peerPort };

                    if (!restored.Peers.Any(p =>
                        p.IpAddress == newPeer.IpAddress && p.Port == newPeer.Port))
                    {
                        restored.Peers.Add(newPeer);
                    }

                    p2pService.AddPeer(newPeer.IpAddress, newPeer.Port.ToString());
                    await storage.SavePeersAsync(restored.Peers);
                }
            }

            p2pService.StartListening();
            Console.WriteLine($"\nNode is listening on port {port}.");

            using var saveStateLock = new SemaphoreSlim(1, 1);

            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(2));

                while (true)
                {
                    try
                    {
                        await p2pService.SynchronizeWithPeersAsync();
                        await SaveStateAsync();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[AUTO SYNC] Error: {ex.Message}");
                    }

                    await Task.Delay(TimeSpan.FromSeconds(15));
                }
            });

            while (true)
            {
                Console.WriteLine("\n========== MENU ==========");
                Console.WriteLine($"Node port: {port}");
                Console.WriteLine($"Active wallet: {activeWallet?.Name ?? "None"}");
                Console.WriteLine("\n1. Mine Block");
                Console.WriteLine("2. Send Transaction");
                Console.WriteLine("3. Display Blockchain");
                Console.WriteLine("4. Display Mempool");
                Console.WriteLine("5. Check Blockchain Validity");
                Console.WriteLine("6. Find Transaction");
                Console.WriteLine("7. Create Wallet");
                Console.WriteLine("8. Display Wallets");
                Console.WriteLine("9. Select Active Wallet");
                Console.WriteLine("10. Synchronize Blockchain");
                Console.WriteLine("11. Display Network Peers");
                Console.WriteLine("12. Save Node State");
                Console.WriteLine("13. Request and verify Merkle Proof from peer");
                Console.WriteLine("0. Exit");
                Console.Write("\nChoose option: ");

                string? choice = Console.ReadLine();
                Console.Clear();

                switch (choice)
                {
                    case "1":
                        {
                            if (activeWallet == null)
                            {
                                Console.WriteLine("Select an active wallet first!");
                                break;
                            }

                            var newBlock = await blockChainService.MineBlock(activeWallet.Address);
                            Console.WriteLine($"Block #{newBlock.Index} mined!");

                            await p2pService.SendBroadcastAsync("Block", newBlock);
                            await SaveStateAsync();
                            break;
                        }

                    case "2":
                        {
                            if (activeWallet == null)
                            {
                                Console.WriteLine("Select an active wallet first!");
                                break;
                            }

                            Console.Write("Recipient address: ");
                            string? recipient = Console.ReadLine();

                            if (!walletService.IsValidAddress(recipient ?? ""))
                            {
                                Console.WriteLine("Invalid recipient address!");
                                break;
                            }

                            Console.Write("Amount: ");

                            if (!decimal.TryParse(Console.ReadLine(), out decimal amount) || amount <= 0)
                            {
                                Console.WriteLine("Invalid amount!");
                                break;
                            }

                            Console.Write("Fee: ");

                            if (!decimal.TryParse(Console.ReadLine(), out decimal fee) || fee < 0)
                            {
                                Console.WriteLine("Invalid fee!");
                                break;
                            }

                            var transaction = transactionService.CreateTransaction(
                                activeWallet.Address,
                                recipient!,
                                amount,
                                fee,
                                activeWallet
                            );

                            if (transaction == null)
                            {
                                Console.WriteLine("Transaction creation failed!");
                                break;
                            }

                            var result = blockChainService.AddTransaction(transaction);

                            if (result.isValid)
                            {
                                Console.WriteLine("Transaction added successfully!");

                                await p2pService.SendBroadcastAsync("Transaction", transaction);
                                await storage.SaveMempoolAsync(blockChainService);
                            }
                            else
                            {
                                Console.WriteLine(result.errorMessage);
                            }

                            break;
                        }

                    case "3":
                        {
                            displayService.DisplayChain(blockChainService);
                            break;
                        }

                    case "4":
                        {
                            if (blockChainService.Mempool.Count == 0)
                            {
                                Console.WriteLine("Mempool is empty!");
                            }
                            else
                            {
                                Console.WriteLine($"Mempool Count: {blockChainService.Mempool.Count}");
                                displayService.DisplayMempool(blockChainService.Mempool.Pending.ToList());
                            }

                            break;
                        }

                    case "5":
                        {
                            bool isValid = blockChainService.IsChainValid(blockChainService.Chain);

                            Console.WriteLine(isValid ? "Blockchain is valid!" : "Blockchain is invalid!");
                            break;
                        }

                    case "6":
                        {
                            Console.Write("Transaction ID: ");
                            string? id = Console.ReadLine();

                            if (string.IsNullOrWhiteSpace(id))
                                break;

                            var result = blockChainService.FindTransaction(id);
                            Console.WriteLine($"Status: {result.Status}");

                            if (result.Transaction == null)
                            {
                                Console.WriteLine("Transaction was not found in the blockchain or Mempool.");
                            }
                            else
                            {
                                Console.WriteLine(result.Transaction);

                                if (result.Block != null)
                                {
                                    Console.WriteLine($"Block number: {result.Block.Index}");
                                    Console.WriteLine($"Confirmations: {result.Confirmations}");
                                    Console.WriteLine($"Block hash: {result.Block.Hash}");
                                    Console.WriteLine($"Merkle Root: {result.Block.MerkleRoot}");
                                }
                                else
                                {
                                    Console.WriteLine("Block number: not assigned (transaction is pending).");
                                    Console.WriteLine("Confirmations: 0");
                                }
                            }

                            break;
                        }

                    case "7":
                        {
                            Console.Write("Enter wallet name: ");
                            string? name = Console.ReadLine();

                            if (string.IsNullOrWhiteSpace(name))
                            {
                                Console.WriteLine("Wallet name cannot be empty!");
                                break;
                            }

                            var newWallet = walletService.CreateWallet(name);
                            wallets.Add(newWallet);

                            if (activeWallet == null)
                            {
                                activeWallet = newWallet;
                                activeWalletAddress = newWallet.Address;
                                await storage.SaveActiveWalletAsync(activeWalletAddress);
                            }

                            await storage.SaveWalletsAsync(wallets);

                            Console.WriteLine("\nWallet created!");
                            Console.WriteLine($"Name: {newWallet.Name}");
                            Console.WriteLine($"Address: {newWallet.Address}");
                            break;
                        }

                    case "8":
                        {
                            Console.WriteLine("========== WALLETS ==========");

                            for (int i = 0; i < wallets.Count; i++)
                            {
                                var wallet = wallets[i];
                                decimal confirmedBalance = blockChainService.GetBalance(wallet.Address);
                                decimal availableBalance = blockChainService.GetAvailableBalance(wallet.Address);
                                decimal reservedBalance = confirmedBalance - availableBalance;

                                Console.WriteLine($"\nWallet ID: {i}");
                                Console.WriteLine($"Name: {wallet.Name}");
                                Console.WriteLine($"Address: {wallet.Address}");
                                Console.WriteLine($"Confirmed balance: {confirmedBalance}");
                                Console.WriteLine($"Reserved balance: {reservedBalance}");
                                Console.WriteLine($"Available balance: {availableBalance}");

                                if (wallet.Address == activeWalletAddress)
                                    Console.WriteLine("[ACTIVE]");
                            }

                            break;
                        }

                    case "9":
                        {
                            if (wallets.Count == 0)
                            {
                                Console.WriteLine("No wallets available!");
                                break;
                            }

                            Console.WriteLine("Select wallet:");

                            for (int i = 0; i < wallets.Count; i++)
                                Console.WriteLine($"{i}. {wallets[i].Name} - {wallets[i].Address}");

                            Console.Write("\nWallet ID: ");

                            if (!int.TryParse(Console.ReadLine(), out int walletIndex) || walletIndex < 0 || walletIndex >= wallets.Count)
                            {
                                Console.WriteLine("Invalid wallet ID!");
                                break;
                            }

                            activeWallet = wallets[walletIndex];
                            activeWalletAddress = activeWallet.Address;

                            await storage.SaveActiveWalletAsync(activeWalletAddress);
                            Console.WriteLine($"Active wallet: {activeWallet.Name}");
                            break;
                        }

                    case "10":
                        {
                            Console.WriteLine("Starting blockchain synchronization...");

                            await p2pService.SynchronizeWithPeersAsync();

                            await SaveStateAsync();

                            Console.WriteLine("Synchronization completed!");

                            break;
                        }

                    case "11":
                        {
                            var peers = p2pService.GetPeers();

                            Console.WriteLine("===== NETWORK PEERS =====");

                            if (peers.Count == 0)
                            {
                                Console.WriteLine("No peers found.");
                            }

                            foreach (var peer in peers)
                            {
                                Console.WriteLine($"{peer.IpAddress}:{peer.Port}");
                            }

                            break;
                        }

                    case "12":
                        {
                            await SaveStateAsync();

                            Console.WriteLine("Node state saved!");

                            break;
                        }

                    case "13":
                        {
                            var peers = p2pService.GetPeers();

                            if (peers.Count == 0)
                            {
                                Console.WriteLine("No peers available.");
                                break;
                            }

                            Console.WriteLine("Available peers:");

                            for (int i = 0; i < peers.Count; i++)
                                Console.WriteLine($"{i}. {peers[i].Address}");

                            Console.Write("Peer number: ");

                            if (!int.TryParse(Console.ReadLine(), out int peerIndex) ||
                                peerIndex < 0 || peerIndex >= peers.Count)
                            {
                                Console.WriteLine("Invalid peer number.");
                                break;
                            }

                            Console.Write("Transaction ID: ");
                            string? txId = Console.ReadLine();

                            if (string.IsNullOrWhiteSpace(txId))
                            {
                                Console.WriteLine("Transaction ID is required.");
                                break;
                            }

                            var peer = peers[peerIndex];

                            var remoteProof = await p2pService.RequestMerkleProofAsync(
                                txId, peer.IpAddress, peer.Port);

                            if (remoteProof == null || !remoteProof.Found)
                            {
                                Console.WriteLine(remoteProof?.Message ?? "Peer did not return a proof.");
                                break;
                            }

                            Console.WriteLine($"Proof received for transaction {remoteProof.TransactionId}");
                            Console.WriteLine($"Block: {remoteProof.BlockIndex}");
                            Console.WriteLine($"Merkle Root: {remoteProof.MerkleRoot}");

                            for (int i = 0; i < remoteProof.Proof.Count; i++)
                            {
                                var step = remoteProof.Proof[i];

                                Console.WriteLine($"Level {i + 1}: {(step.IsLeft ? "LEFT sibling" : "RIGHT sibling")} = {step.Hash}");
                            }

                            bool proofValid = blockChainService.VerifyRemoteMerkleProof(remoteProof, out string verificationMessage);

                            Console.WriteLine(verificationMessage);
                            break;
                        }

                    case "0":
                        {
                            await SaveStateAsync();

                            Console.WriteLine("Node state saved.");
                            Console.WriteLine("Goodbye!");
                            return;
                        }

                    default:
                        {
                            Console.WriteLine("Unknown command!");
                            break;
                        }
                }
            }

            async Task SaveStateAsync()
            {
                await saveStateLock.WaitAsync();

                try
                {
                    var currentPeers = p2pService.GetPeers();

                    foreach (var peer in currentPeers)
                    {
                        if (!restored.Peers.Any(p =>
                            p.IpAddress == peer.IpAddress && p.Port == peer.Port))
                        {
                            restored.Peers.Add(peer);
                        }
                    }

                    await storage.SaveAllAsync(
                        blockChainService, wallets, activeWalletAddress, restored.Peers);
                }
                finally
                {
                    saveStateLock.Release();
                }
            }
        }
    }
}