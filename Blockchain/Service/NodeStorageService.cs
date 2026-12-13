
using System.Text.Json;
using Blockchain.Models;

namespace Blockchain.Service
{
    public class NodeStorageService
    {
        private readonly string _nodeDirectory;

        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true
        };

        public NodeStorageService(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId) || nodeId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new ArgumentException("Invalid node ID.");
            }

            _nodeDirectory = Path.Combine(
                AppContext.BaseDirectory,
                "data",
                nodeId
            );

            Directory.CreateDirectory(_nodeDirectory);
        }

        private string GetPath(string fileName)
        {
            return Path.Combine(_nodeDirectory, fileName);
        }

        private async Task SaveFileAsync<T>(string fileName, T data)
        {
            string path = GetPath(fileName);
            string tempPath = path + ".tmp";

            try
            {
                string json = JsonSerializer.Serialize(data, _jsonOptions);

                await File.WriteAllTextAsync(tempPath, json);

                File.Move(tempPath, path, true);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        private async Task<T?> LoadFileAsync<T>(string fileName)
        {
            string path = GetPath(fileName);

            if (!File.Exists(path))
                return default;

            try
            {
                string json = await File.ReadAllTextAsync(path);

                return JsonSerializer.Deserialize<T>(json, _jsonOptions);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"Corrupted file {fileName}: {ex.Message}");

                return default;
            }
            catch (IOException ex)
            {
                Console.WriteLine($"Cannot read {fileName}: {ex.Message}");

                return default;
            }
        }

        public async Task SaveBlockchainAsync(BlockChain blockchain)
        {
            await SaveFileAsync("blockchain.json", blockchain.Chain);
        }

        public async Task<bool> LoadBlockchainAsync(BlockChain blockchain)
        {
            var loadedChain = await LoadFileAsync<List<Block>>("blockchain.json");

            if (loadedChain == null || loadedChain.Count == 0)
                return false;

            if (!blockchain.IsChainValid(loadedChain))
            {
                Console.WriteLine("Saved blockchain is invalid. Keeping current chain.");
                return false;
            }

            blockchain.Chain = loadedChain;

            blockchain.RevalidateMempool();

            return true;
        }

        public async Task SaveMempoolAsync(BlockChain blockchain)
        {
            await SaveFileAsync("mempool.json", blockchain.Mempool.Pending.ToList());
        }

        public async Task LoadMempoolAsync(BlockChain blockchain)
        {
            var transactions = await LoadFileAsync<List<Transaction>>("mempool.json");

            if (transactions == null)
                return;

            foreach (var transaction in transactions)
            {
                if (transaction == null)
                    continue;

                var result = blockchain.AddTransaction(transaction);

                if (!result.isValid)
                {
                    Console.WriteLine($"Mempool transaction rejected: {result.errorMessage}");
                }
            }

            blockchain.RevalidateMempool();
        }

        public async Task SaveWalletsAsync(List<Wallet> wallets)
        {
            var walletData = wallets.Select(wallet => new WalletData
            {
                Name = wallet.Name,
                Address = wallet.Address,
                PublicKey = wallet.PublicKey,
                PrivateKey = wallet.ExportPrivateKey()
            }).ToList();

            await SaveFileAsync("wallets.json", walletData);
        }

        public async Task<List<Wallet>> LoadWalletsAsync()
        {
            var walletData = await LoadFileAsync<List<WalletData>>("wallets.json");

            var wallets = new List<Wallet>();

            if (walletData == null)
                return wallets;

            var walletService = new WalletService();

            foreach (var data in walletData)
            {
                try
                {
                    if (data.PublicKey == null || data.PrivateKey == null || walletService.GetAddress(data.PublicKey) != data.Address)
                    {
                        continue;
                    }

                    wallets.Add(new Wallet(data.Name, data.Address, data.PublicKey, data.PrivateKey));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Wallet skipped: {ex.Message}");
                }
            }

            return wallets;
        }

        public async Task SaveActiveWalletAsync(string? address)
        {
            await SaveFileAsync("settings.json",
                new NodeSettings
                {
                    ActiveWalletAddress = address
                }
            );
        }

        public async Task<string?> LoadActiveWalletAsync()
        {
            var settings = await LoadFileAsync<NodeSettings>("settings.json");

            return settings?.ActiveWalletAddress;
        }


        public async Task SavePeersAsync(List<Peer> peers)
        {
            await SaveFileAsync("peers.json", peers);
        }

        public async Task<List<Peer>> LoadPeersAsync()
        {
            return await LoadFileAsync<List<Peer>>("peers.json") ?? new List<Peer>();
        }


        public async Task SaveAllAsync(BlockChain blockchain, List<Wallet> wallets, string? activeWalletAddress, List<Peer> peers)
        {
            await SaveBlockchainAsync(blockchain);
            await SaveMempoolAsync(blockchain);
            await SaveWalletsAsync(wallets);
            await SaveActiveWalletAsync(activeWalletAddress);
            await SavePeersAsync(peers);
        }

        public async Task<RestoredNodeData> LoadAllAsync(BlockChain blockchain)
        {
            await LoadBlockchainAsync(blockchain);
            var wallets = await LoadWalletsAsync();
            var activeWallet = await LoadActiveWalletAsync();
            var peers = await LoadPeersAsync();
            await LoadMempoolAsync(blockchain);

            if (activeWallet != null && !wallets.Any(w => w.Address == activeWallet))
            {
                activeWallet = null;
            }

            return new RestoredNodeData
            {
                Wallets = wallets,
                ActiveWalletAddress = activeWallet,
                Peers = peers
            };
        }
    }
}
