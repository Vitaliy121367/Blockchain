using Blockchain.Models;
using Blockchain.Service;
using System.Diagnostics;
using System.Reflection.Metadata;
using System.Transactions;

namespace Blockchain
{
    public class Program
    {
        static async Task Main(string[] args)
        {
            var blockChainService = await BlockChain.CreateAsync();
            var displayService = new DisplayService();
            var transactionService = new TransactionService();
            var balanceService = new BalanceService();
            var merkleService = new MerkleService();

            var walletService = new WalletService();

            List<Wallet> wallets = new List<Wallet>();

            while (true)
            {
                Console.WriteLine("1. Add Block");
                Console.WriteLine("2. Add Transaction");
                Console.WriteLine("3. Display Chain");
                Console.WriteLine("4. Display Transaction");
                Console.WriteLine("5. Chain Valid");
                Console.WriteLine("7. Create Wallet");
                Console.WriteLine("8. Display Wallets");
                Console.WriteLine("9. Print Transaction History");
                Console.WriteLine("10. Mining Statistics");
                Console.WriteLine("11. Add 5 transactions to Mempool");
                Console.WriteLine("12. Verify Transaction in Chain Test");
                Console.WriteLine("13. Merkle Proof Test");
                Console.WriteLine("0. Exit");

                var enter = Console.ReadLine();
                Console.Clear();
                switch (enter)
                {
                    case "1":
                        Console.Write("Enter wallet id miner: ");
                        int miner = Int32.Parse(Console.ReadLine());
                        await blockChainService.MineBlock(wallets[miner].Address);
                        break;

                    case "2":
                        Console.Write("Enter wallet id from: ");
                        int from = Int32.Parse(Console.ReadLine());
                        Console.Write("Enter wallet id to: ");
                        int to = Int32.Parse(Console.ReadLine());
                        Console.Write("Enter amount: ");
                        decimal amount = decimal.Parse(Console.ReadLine());
                        Console.Write("Enter wallet id: ");
                        int walletId = Int32.Parse(Console.ReadLine());
                        Console.Write("Enter fee: ");
                        decimal fee = decimal.Parse(Console.ReadLine());
                        blockChainService.Mempool.AddTransaction(transactionService.CreateTransaction(wallets[from].Address, wallets[to].Address, amount, wallets[walletId], fee));
                        break;

                    case "3":
                        displayService.DisplayChain(blockChainService);
                        break;

                    case "4":
                        displayService.DisplayMempool(blockChainService.Mempool.Pending.ToList());
                        break;

                    case "5":
                        Console.WriteLine(blockChainService.IsChainValid());
                        break;

                    case "7":
                        Console.Write("Enter name for wallet: ");
                        var nameForWallet = Console.ReadLine();
                        var newWallet = walletService.CreateWallet(nameForWallet);
                        Console.WriteLine($"newWallet name: {newWallet.Address}");
                        wallets.Add(newWallet);
                        break;

                    case "8":
                        for (int i = 0; i < wallets.Count; i++)
                        {
                            Console.WriteLine($"Wallet id {i}, Name: {wallets[i].Name}, Address: {wallets[i].Address}, Available balance: {blockChainService.GetAvailableBalance(wallets[i].Address)}");
                        }
                        break;

                    case "9":
                        Console.Write("Enter wallet id: ");
                        int idWallet = Int32.Parse(Console.ReadLine());
                        displayService.PrintTransactionHistory(blockChainService, wallets[idWallet]);
                        break;

                    case "10":
                        Console.WriteLine($"Total coins created: {blockChainService.GetTotalCreatedCoins()}");
                        break;

                    case "11":

                        for (int i = 1; i <= 2; i++)
                        {
                            var wallet = walletService.CreateWallet($"Wallet{i}");
                            wallets.Add(wallet);

                            Console.WriteLine($"Wallet ID: {i - 1}, Name: {wallet.Name}, Address: {wallet.Address}");
                        }
                        await blockChainService.MineBlock(wallets[0].Address);

                        Console.WriteLine("\n5 wallets successfully created!");

                        int[] fees = { 3, 5, 1, 8, 2, 9, 4, 7, 6 };
                        for (int i = 0; i < 9; i++)
                        {
                            try
                            {
                                var transaction = transactionService.CreateTransaction(
                                    wallets[0].Address,  
                                    wallets[1].Address, 
                                    1,                   
                                    wallets[0],
                                    fees[i]
                                );

                                blockChainService.Mempool.AddTransaction(transaction);

                                Console.WriteLine($"Transaction {i} added!");
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"Transaction {i} error: {ex.Message}");
                            }
                        }

                        Console.WriteLine("Finished adding transactions!");
                        break;

                    case "12":
                        var block = blockChainService.Chain[2];

                        if (block == null)
                        {
                            Console.WriteLine("No transactions in blockchain!");
                            break;
                        }

                        string txId = block.Transaction[0].Id;

                        Console.WriteLine($"Testing Transaction ID: {txId}");

                        bool result = blockChainService.VerifyTransactionInChain(txId);

                        Console.WriteLine(result
                            ? "Transaction verified successfully!"
                            : "Transaction verification failed!");

                        break;

                    case "13":
                        Console.Write("Enter block index: ");
                        int blockIndex = int.Parse(Console.ReadLine());
                        Console.Write("Enter transaction index: ");
                        int txIndex = int.Parse(Console.ReadLine());

                        var testBlock = blockChainService.Chain[blockIndex];

                        if (testBlock == null)
                        {
                            Console.WriteLine("No transactions found!");
                            break;
                        }

                        var transactions = testBlock.Transaction.ToList();

                        var lastTransaction = transactions[txIndex];

                        string merkleRoot = merkleService.ComputeMerkleRoot(transactions);

                        var proof = merkleService.BuildMerkleProof(transactions, lastTransaction.Id);

                        bool isValid = merkleService.VerifyMerkleProof(lastTransaction, proof, merkleRoot);

                        Console.WriteLine($"Transaction count: {transactions.Count}");
                        Console.WriteLine($"Proof levels: {proof.Count}");
                        Console.WriteLine($"Merkle Root matches: {merkleRoot == testBlock.MerkleRoot}");

                        displayService.DisplayMerkleProof(lastTransaction, merkleRoot, proof, isValid);

                        break;

                    case "0":
                        return;

                    default:
                        Console.WriteLine("Error");
                        break;
                }
            }
        }
    }
}