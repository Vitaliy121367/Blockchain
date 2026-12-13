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
                Console.WriteLine("9. Sync Chain");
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
                        Console.WriteLine(blockChainService.IsChainValid(blockChainService.Chain));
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
                        p2pService.SendBroadcastAsync("GET_CHAIN", "");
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