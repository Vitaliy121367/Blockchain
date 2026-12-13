using Blockchain.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Blockchain.Service
{
    public class BlockChain
    {
        private int _difficulty = 1;
        public readonly decimal _targetBlockTime = 10; // Target block time in seconds
        public readonly int _adjustEveryNBlocks = 3; // Number of blocks after which difficulty is adjusted
        private readonly decimal _miningReward = 10;
        private readonly int maxTransactionsPerBlock = 3;
        public List<Block> Chain { get; set; }
        private readonly HashingService _hashingService;
        private readonly MiningService _miningService;
        private readonly TransactionService _transactionService;
        private readonly WalletService _walletService;
        private readonly BalanceService _balanceService;
        private readonly MerkleService _merkleService;
        public Mempool Mempool { get; private set; }

        private BlockChain()
        {
            Chain = new List<Block>();
            _hashingService = new HashingService();
            _miningService = new MiningService();
            _transactionService = new TransactionService();
            _walletService = new WalletService();
            _balanceService = new BalanceService();
            Mempool = new Mempool(_transactionService);
            _merkleService = new MerkleService();
        }

        public static async Task<BlockChain> CreateAsync()
        {
            var blockchain = new BlockChain();

            await blockchain.AddGenesisBlock();

            return blockchain;
        }

        private async Task AddGenesisBlock()
        {
            var genesisBlock = new Block
            {
                Index = 0,
                Transaction = new List<Transaction>(),
                PreviousHash = "0",
                TimeStamp = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                MerkleRoot = _merkleService.ComputeMerkleRoot(new List<Transaction>()),
                DifficultyAtMining = 1,
                Nonce = 0
            };

            await _miningService.AsyncMineBlock(genesisBlock, 1);
            Chain.Add(genesisBlock);
        }

        public async Task<Block> AddBlock(List<Transaction> transactions)
        {
            if(!ValidBlockTransactions(transactions, Chain, Mempool.Pending.ToList()))
            {
                throw new InvalidOperationException("Invalid transactions for the new block.");
            }

            var lastBlock = Chain[Chain.Count - 1];

            var merkleRoot = _merkleService.ComputeMerkleRoot(transactions);

            var newBlock = new Block
            {
                Index = lastBlock.Index + 1,
                Transaction = new List<Transaction>(transactions),
                PreviousHash = lastBlock.Hash,
                TimeStamp = DateTime.UtcNow,
                DifficultyAtMining = _difficulty,
                MerkleRoot = merkleRoot,
            };

            await _miningService.AsyncMineBlock(newBlock, _difficulty);

            Chain.Add(newBlock);

            AdjustDifficulty();
            return newBlock;
        }

        private bool ValidBlockTransactions(List<Transaction> transactions, List<Block> chain, List<Transaction> mempool)
        {
            if (transactions == null ||
                transactions.Count == 0 ||
                transactions.Count > maxTransactionsPerBlock + 1 ||
                transactions.Any(t => t == null))
            {
                return false;
            }

            var coinbaseTransactions = transactions
                .Where(t => t.isCoinBase)
                .ToList();

            if (coinbaseTransactions.Count != 1 ||
                !transactions[0].isCoinBase)
            {
                return false;
            }

            var selectedIds = transactions
                .Select(t => t.Id)
                .ToHashSet();

            var pendingNotIncluded = mempool
                .Where(t => !selectedIds.Contains(t.Id))
                .ToList();

            var acceptedTransactions = new List<Transaction>();

            foreach (var tx in transactions.Skip(1))
            {
                if (tx.isCoinBase)
                {
                    return false;
                }

                var reservations = pendingNotIncluded
                    .Concat(acceptedTransactions)
                    .ToList();

                var validationResult = _transactionService.ValidTransactionBalance(
                    tx,
                    chain,
                    reservations
                );

                if (!validationResult.isValid)
                {
                    Console.WriteLine(
                        $"Transaction {tx.Id} rejected: {validationResult.errorMessage}"
                    );

                    return false;
                }

                acceptedTransactions.Add(tx);
            }
            return true;
        }

        public async Task<Block> MineBlock(string minerAddress)
        {
            Mempool.ClearExpiredTransactions();
            var pendingTransactions = Mempool.PeekTransactions(maxTransactionsPerBlock);
            var totalFees = pendingTransactions.Sum(t => t.Fee);
            var coinbaseTransaction = Transaction.CreateCoinBaseTransaction(minerAddress, _miningReward + totalFees);

            pendingTransactions.Insert(0, coinbaseTransaction);
            var newBlock = await AddBlock(pendingTransactions);
            Mempool.RemoveTransaction(pendingTransactions);
            RevalidateMempool();
            return newBlock;
        }

        public (bool isValid, string errorMessage) AddTransaction(Transaction? transaction)
        {
            if (transaction == null)
            {
                return (false, "Transaction cannot be null.");
            }

            var balanceCheck = _transactionService.ValidBalance(
                transaction,
                Chain,
                Mempool.Pending.ToList());

            if (!balanceCheck.isValid)
            {
                return balanceCheck;
            }

            return Mempool.AddTransaction(transaction);
        }

        private void AdjustDifficulty()
        {
            var rexentBlock = Chain.Where(b => b.Index > 0).TakeLast(_adjustEveryNBlocks).ToList();
            if (rexentBlock.Count < _adjustEveryNBlocks)
            {
                return; // Not enough blocks to adjust difficulty
            }
            var avgTime = rexentBlock.Average(b => (b.MiningDuration));
            if (avgTime < _targetBlockTime)
            {
                _difficulty++;
                Console.WriteLine($"Difficulty increased to {_difficulty}");
            }
            else if (avgTime > _targetBlockTime)
            {
                _difficulty = Math.Max(1, _difficulty - 1);
                Console.WriteLine($"Difficulty decreased to {_difficulty}");
            }
        }

        public bool IsChainValid(List<Block> chain)
        {
            for (int i = 1; i < chain.Count; i++)
            {
                if(!ValidBlock(chain[i], chain.Take(i).ToList()))
                {
                    return false;
                }
            }
            return true;
        }

        public Block? SearchBlockByIndex(int index)
        {
            return Chain.Find(b => b.Index == index);
        }

        //public List<Block>? SearchBlocksByData(string text)
        //{
        //    if (string.IsNullOrEmpty(text))
        //    {
        //        return new List<Block>();
        //    }
        //    List<Block> blocks = Chain.FindAll(b => b.Data.Contains(text));
        //    return blocks;
        //}

        public async Task RepairChain(int startIndex)
        {
            if (startIndex < 0 || startIndex >= Chain.Count)
                return;

            DateTime timeStart = DateTime.Now;

            for (int i = startIndex; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];

                if (i > 0)
                {
                    currentBlock.PreviousHash = Chain[i - 1].Hash;
                }

                await _miningService.AsyncMineBlock(currentBlock, _difficulty);
            }

            DateTime timeEnd = DateTime.Now;

            Console.WriteLine($"Chain repaired: {Chain.Count - startIndex}");
            Console.WriteLine($"Time: {timeEnd - timeStart}");
            Console.WriteLine(new string('-', 50));
        }

        public void PrintDifficultyHistory()
        {
            foreach (var block in Chain)
            {
                Console.WriteLine($"Index: {block.Index}, Difficulty: {block.DifficultyAtMining}, Nonce: {block.Nonce}, MiningDuration: {block.MiningDuration}");
            }
        }

        public string FindFirstInvalidBlock()
        {
            for (int i = 1; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];
                var previousBlock = Chain[i - 1];
                if (currentBlock.Index == 0)
                {
                    continue; // Skip genesis block
                }
                if (!currentBlock.Hash.StartsWith(new string('0', currentBlock.DifficultyAtMining)))
                {
                    return $"Block {currentBlock.Index} Proof of Work Error";
                }
                if (currentBlock.PreviousHash != previousBlock.Hash)
                {
                    return $"Block {currentBlock.Index} PreviousHash Error";
                }
                if (currentBlock.Hash != _hashingService.ComputeBlockHash(currentBlock))
                {
                    return $"Block {currentBlock.Index} Hash Error";
                }
            }
            return "Chain is valid";
        }

        public void FindTransactionById(string id)
        {
            var block = Chain.FirstOrDefault(b => b.Transaction.Any(t => t.Id == id));
            if (block == null)
            {
                Console.WriteLine($"Transaction not found");
                return;
            }
            var transaction = block.Transaction.FirstOrDefault(t => t.Id == id);
            if (block != null && transaction != null)
            {
                Console.WriteLine($"Block Id: {block.Index}");
                Console.WriteLine(transaction);
                return;
            }
        }
        public List<Transaction>? FindTransactionByUser(string user, string filter="all")
        {
            if (filter=="all")
            {
                List<Transaction> transactions = Chain.SelectMany(b => b.Transaction).Where(t => t.From == user || t.To == user).ToList();
                return transactions;
            }
            else if (filter == "from")
            {
                List<Transaction> transactions = Chain.SelectMany(b => b.Transaction).Where(t => t.From == user).ToList();
                return transactions;
            }
            else if (filter == "to")
            {

                List<Transaction> transactions = Chain.SelectMany(b => b.Transaction).Where(t => t.To == user).ToList();
                return transactions;
            }
            return null;
        }


        public bool AuditBlockchain()
        {
            int BlockCount = Chain.Count;
            int TransactionCount = 0;
            decimal TransactionSum = 0;
            bool isValid = true;

            Dictionary<string, int> userOperations = new Dictionary<string, int>();

            for (int i = 1; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];
                var previousBlock = Chain[i - 1];

                if (currentBlock.Index == 0)
                    continue;

                if (currentBlock.Hash != _hashingService.ComputeBlockHash(currentBlock))
                {
                    Console.WriteLine($"Block {currentBlock.Index} Hash Error");
                    isValid = false;
                }

                if (currentBlock.PreviousHash != previousBlock.Hash)
                {
                    Console.WriteLine($"Block {currentBlock.Index} PreviousHash Error");
                    isValid = false;
                }

                if (!currentBlock.Hash.StartsWith(new string('0', currentBlock.DifficultyAtMining)))
                {
                    Console.WriteLine($"Block {currentBlock.Index} Proof of Work Error");
                    isValid = false;
                }

                foreach (var item in currentBlock.Transaction)
                {
                    if (item == null)
                        continue;

                    TransactionCount++;
                    TransactionSum += item.Amount;

                    var isValidItem = _transactionService.ValidTransaction(item);

                    if (!isValidItem.isValid)
                    {
                        Console.WriteLine(isValidItem.errorMessage);
                        isValid = false;
                    }

                    int alreadyExists = Chain
                        .SelectMany(b => b.Transaction)
                        .Count(t => t != null && t.Id == item.Id);

                    if (alreadyExists > 1)
                    {
                        Console.WriteLine($"Transaction ID {item.Id} already exists in Blockchain.");
                        isValid = false;
                    }

                    string userId = item.From;

                    if (!string.IsNullOrEmpty(userId))
                    {
                        if (userOperations.ContainsKey(userId))
                            userOperations[userId]++;
                        else
                            userOperations[userId] = 1;
                    }
                }
            }

            var mostActiveUser = userOperations
                .OrderByDescending(x => x.Value)
                .FirstOrDefault();

            Console.WriteLine($"Block Count: {BlockCount},");
            Console.WriteLine($"Transaction Count: {TransactionCount},");
            Console.WriteLine($"Transaction Sum: {TransactionSum}");
            Console.WriteLine($"Most Active User: {mostActiveUser.Key ?? "None"}");
            Console.WriteLine($"User Operations: {mostActiveUser.Value}");
            Console.WriteLine($"IsValid: {isValid}");

            return isValid;
        }

        public decimal GetBalance(string address)
        {
            return _balanceService.GetBalance(address, Chain);
        }

        public decimal GetAvailableBalance(string address)
        {
            Mempool.ClearExpiredTransactions();
            return _balanceService.GetAvailableBalance(address, Chain, Mempool.Pending.ToList());
        }


        public decimal GetTotalCreatedCoins()
        {
            decimal totalCoins = 0;

            foreach (var block in Chain)
            {
                foreach (var transaction in block.Transaction)
                {
                    if (transaction == null)
                        continue;

                    if (transaction.From == "COINBASE")
                    {
                        totalCoins += transaction.Amount;
                    }
                }
            }

            return totalCoins;
        }

        public decimal GetCurrentReward()
        {
            decimal reward = _miningReward;

            for (int i = 0; i < Chain.Count / 5; i++)
            {
                reward /= 2;
            }

            return reward;
        }
        public bool VerifyTransactionInChain(string txId)
        {
            foreach (var block in Chain)
            {
                int index = block.Transaction.FindIndex(t => t.Id == txId);
                Console.WriteLine($"Transaction {txId} found in block {block.Index} at index {index}");
                if (index != -1)
                {
                    string merkleRoot = _merkleService.ComputeMerkleRoot(block.Transaction);

                    return merkleRoot == block.MerkleRoot;
                }
            }

            return false;
        }
        public decimal GetTotalFeesCollected()
        {
            return Chain
                .SelectMany(block => block.Transaction)
                .Where(tx => !tx.isCoinBase)
                .Sum(tx => tx.Fee);
        }

        public decimal GetTotalMiningCoins()
        {
            decimal coinbaseAmount = Chain
                .SelectMany(block => block.Transaction)
                .Where(tx => tx.isCoinBase)
                .Sum(tx => tx.Amount);

            return coinbaseAmount - GetTotalFeesCollected();
        }

        public void EconomyAudit(List<Wallet> wallets)
        {
            decimal totalBalance = 0;

            foreach (var wallet in wallets)
            {
                decimal balance = GetBalance(wallet.Address);
                totalBalance += balance;
            }

            decimal totalFees = GetTotalFeesCollected();
            decimal totalMiningCoins = GetTotalMiningCoins();


            Console.WriteLine($"Total wallets: {wallets.Count}");

            Console.WriteLine($"Total balance of all wallets: {totalBalance}");

            Console.WriteLine($"Total fees collected: {totalFees}");

            Console.WriteLine($"Total coins created by mining: {totalMiningCoins}");
        }

        private bool ValidBlock(Block block, List<Block> chain)
        {
            if (block == null || block.Transaction == null || block.Transaction.Count == 0)
            {
                return false;
            }
            if (!ValidBlockTransactions(block.Transaction, Chain, Mempool.Pending.ToList()))
            {
                return false;
            }
            var lastBlock = chain.Last();
            if (lastBlock.Hash != block.PreviousHash)
            {
                return false;
            }
            if(block.Hash.Substring(0, block.DifficultyAtMining) != new string('0', block.DifficultyAtMining))
            {
                return false;
            }
            if (block.MerkleRoot != _merkleService.ComputeMerkleRoot(block.Transaction))
            {
                return false;
            }
            return true;
        }

        public bool TryAbbBlock(Block block)
        {
            if (!ValidBlock(block, Chain))
            {
                Console.WriteLine("Block rejected!");
                return false;
            }

            Chain.Add(block);

            Mempool.RemoveTransaction(block.Transaction);

            RevalidateMempool();

            return true;
        }
        public bool TryReplaceChane(List<Block> newChain)
        {
            if(newChain == null || newChain.Count <= Chain.Count)
            {
                return false;
            }

            var mychainWork = GetChainWork(Chain);
            var newChainWork = GetChainWork(newChain);
            if(newChainWork <= mychainWork)
            {
                return false;
            }

            if (!IsChainValid(newChain))
            {
                return false;
            }

            var transactions = Mempool.Pending.Concat(Chain.SelectMany(b => b.Transaction)).Where(t => !t.isCoinBase).DistinctBy(t => t.Id).ToList();

            Chain = new List<Block>(newChain);
            Mempool.RemoveTransaction(Mempool.Pending.ToList());
            foreach(var item in transactions)
            {
                Mempool.AddTransaction(item);
            }

            return true;
        }

        public void RevalidateMempool()
        {
            var rejectedTransactions = new List<Transaction>();

            foreach (var transaction in Mempool.Pending)
            {
                var otherTransactions = Mempool.Pending
                    .Where(t => t.Id != transaction.Id)
                    .ToList();

                var validationResult = _transactionService.ValidTransactionBalance(
                    transaction,
                    Chain,
                    otherTransactions
                );

                if (!validationResult.isValid)
                {
                    rejectedTransactions.Add(transaction);
                }
            }

            Mempool.RemoveTransaction(rejectedTransactions);
        }

        public BigInteger GetChainWork(List<Block> chain)
        {
            BigInteger totalWork = 0;
            foreach (var block in chain)
            {
                totalWork += BigInteger.Pow(16, block.DifficultyAtMining);
            }
            return totalWork;
        }
    }
}
