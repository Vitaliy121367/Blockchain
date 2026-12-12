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
            var orderService = new OrderService();


            Console.Write("Enter your port: ");
            var port = int.Parse(Console.ReadLine()); 

            Console.Write("Enter other port: ");
            var otherPort = Console.ReadLine();

            var p2pService = new P2pService(blockChainService, port);
            p2pService.AddPeer("127.0.0.1", otherPort);
            p2pService.StartListening();


            var walletService = new WalletService();

            List<Wallet> wallets = new List<Wallet>();
            List<Order> orders = new List<Order>();

            var bobwallet = walletService.CreateWallet("Bob");
            var alicewallet = walletService.CreateWallet("Alice");
            var charliewallet = walletService.CreateWallet("Charlie");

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
                Console.WriteLine("14. Economy Audit");
                Console.WriteLine("15. Check Order");
                Console.WriteLine("16. Demonstration of Selling Two Tickets");
                Console.WriteLine("0. Exit");

                var enter = Console.ReadLine();
                Console.Clear();
                switch (enter)
                {
                    case "1":
                        var newBlock = await blockChainService.MineBlock(alicewallet.Address);
                        await p2pService.SendBroadcastAsync("Block", newBlock);
                        break;

                    case "2":
                        var newTransaction = transactionService.CreateTransaction(alicewallet.Address, bobwallet.Address, 1, 1, alicewallet);
                        var resultTransaction = blockChainService.AddTransaction(newTransaction);
                        if (resultTransaction.isValid)
                        {
                            await p2pService.SendBroadcastAsync("Transaction", newTransaction);
                            Console.WriteLine("Transaction has been added");
                        }
                        break;

                    case "3":
                        displayService.DisplayChain(blockChainService);
                        break;

                    case "4":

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
                                    fees[i],
                                    wallets[0]
                                );

                                var transactionResult = blockChainService.AddTransaction(transaction);

                                if (!transactionResult.isValid)
                                {
                                    throw new InvalidOperationException(transactionResult.errorMessage);
                                }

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

                    case "14":
                        blockChainService.EconomyAudit(wallets);
                        break;

                    case "15":
                        if (orders.Count == 0)
                        {
                            Console.WriteLine("No orders exist. Please run option 16 first.");
                            break;
                        }

                        Console.Write("Enter order number: ");

                        int orderId = Int32.Parse(Console.ReadLine());

                        var order = orders.FirstOrDefault(o => o.Id == orderId);

                        if (order == null)
                            Console.WriteLine("Error: Order not found.");
                        else
                            displayService.PrintOrder(blockChainService, order);
                        break;

                    case "16":
                        if (orders.Count > 0)
                        {
                            Console.WriteLine("Orders already exist.");
                            break;
                        }

                        var buyer = walletService.CreateWallet("Concert buyer");
                        var organizer = walletService.CreateWallet("Concert organizer");
                        var _miner = walletService.CreateWallet("Miner");

                        wallets.Add(buyer);
                        wallets.Add(organizer);
                        wallets.Add(_miner);

                        Console.WriteLine("Created wallets for buyer, organizer, and miner.");

                        Console.WriteLine("Providing initial balance to buyer...");
                        await blockChainService.MineBlock(buyer.Address);

                        decimal ticketPrice = 2;
                        decimal _fee = 0.1m;

                        var firstPayment = transactionService.CreateTransaction(buyer.Address, organizer.Address, ticketPrice, _fee, buyer);
                        var secondPayment = transactionService.CreateTransaction(buyer.Address, organizer.Address, ticketPrice, _fee, buyer);

                        if (firstPayment == null || secondPayment == null)
                        {
                            Console.WriteLine("Error creating transactions.");
                            break;
                        }

                        var firstOrder = new Order(1, ticketPrice, firstPayment.Id);
                        var secondOrder = new Order(2, ticketPrice, secondPayment.Id);

                        orders.Add(firstOrder);
                        orders.Add(secondOrder);

                        Console.WriteLine("Created orders:");
                        Console.WriteLine($"Order 1: {firstPayment.Id}");
                        Console.WriteLine($"Order 2: {secondPayment.Id}");

                        var firstResult = blockChainService.AddTransaction(firstPayment);

                        if (!firstResult.isValid)
                        {
                            Console.WriteLine(firstResult.errorMessage);
                            break;
                        }

                        Console.WriteLine("Mining first transaction");
                        await blockChainService.MineBlock(_miner.Address);

                        var secondResult = blockChainService.AddTransaction(secondPayment);

                        if (!secondResult.isValid)
                        {
                            Console.WriteLine(secondResult.errorMessage);
                            break;
                        }

                        displayService.PrintOrder(blockChainService, firstOrder);
                        displayService.PrintOrder(blockChainService, secondOrder);

                        Console.WriteLine($"Gave tickets: {orders.Count(o => o.TicketNumber.HasValue)}");

                        Console.WriteLine("Mining second transaction...");
                        await blockChainService.MineBlock(_miner.Address);

                        Console.WriteLine("===== AFTER CONFIRMING SECOND PAYMENT =====");

                        displayService.PrintOrder(blockChainService, firstOrder);
                        displayService.PrintOrder(blockChainService, secondOrder);

                        Console.WriteLine($"Gave tickets: {orders.Count(o => o.TicketNumber.HasValue)}");

                        Console.WriteLine("===== ECONOMY AUDIT =====");

                        blockChainService.EconomyAudit(wallets);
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