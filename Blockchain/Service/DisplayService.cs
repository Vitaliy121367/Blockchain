using Blockchain.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Service
{
    public class DisplayService
    {
        public void DisplayChain(BlockChain blockChain)
        {
            foreach (var block in blockChain.Chain)
            {
                Console.WriteLine($"Index: {block.Index}");
                Console.WriteLine($"Hash: {block.Hash}");
                Console.WriteLine($"Transaction:");
                foreach (var item in block.Transaction)
                {
                    Console.WriteLine("\t"+item);
                }
                Console.WriteLine($"Previous Hash: {block.PreviousHash}");
                Console.WriteLine($"Timestamp: {block.TimeStamp}");
                Console.WriteLine($"DifficultyAtMining: {block.DifficultyAtMining}");
                Console.WriteLine($"MerkleRoot: {block.MerkleRoot}");
                Console.WriteLine($"Nonce: {block.Nonce}");
                Console.WriteLine(new string('-', 50));
            }
        }
        public void DisplyBlock(Block block)
        {
            Console.WriteLine($"Index: {block.Index}");
            Console.WriteLine($"Hash: {block.Hash}");
            Console.WriteLine($"Transaction:");
            foreach (var item in block.Transaction)
            {
                Console.WriteLine("\t" + item);
            }
            Console.WriteLine($"Previous Hash: {block.PreviousHash}");
            Console.WriteLine($"Timestamp: {block.TimeStamp}");
            Console.WriteLine($"DifficultyAtMining: {block.DifficultyAtMining}");
            Console.WriteLine($"MiningDuration: {block.MiningDuration}");
            Console.WriteLine(new string('-', 50));
        }
        public void PrintTransactionHistory(BlockChain blockchain, Wallet wallet)
        {
            foreach (var block in blockchain.Chain)
            {
                foreach (var item in block.Transaction)
                {
                    if (item.From == wallet.Address || item.To == wallet.Address)
                    {
                        Console.WriteLine(item);
                    }
                }
            }
        }

        public void DisplayMempool(List<Transaction> mempool)
        {
            Console.WriteLine("Pending Transactions in Mempool:");
            foreach (var transaction in mempool)
            {
                Console.WriteLine(transaction);
            }
        }


        public void DisplayMerkleProof(Transaction transaction, string merkleRoot, List<MerkleProofStep> proof, bool isValid)
        {
            Console.WriteLine($"Transaction ID: {transaction.Id}");
            Console.WriteLine($"Merkle Root: {merkleRoot}");
            Console.WriteLine("Proof:");

            if (proof.Count == 0)
            {
                Console.WriteLine("No additional hashes required.");
            }
            else
            {
                for (int i = 0; i < proof.Count; i++)
                {
                    Console.WriteLine($"Level {i + 1}: " + $"{(proof[i].IsLeft ? "Left sibling" : "Right sibling")}");
                    Console.WriteLine($"Hash: {proof[i].Hash}");
                }
            }

            Console.WriteLine(isValid ? "Merkle Proof is valid!" : "Merkle Proof is invalid!");

        }

    }
}
