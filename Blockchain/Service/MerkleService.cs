
using Blockchain.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Blockchain.Service
{
    public class MerkleService
    {
        private readonly HashingService _hashingService = new HashingService();

        public string ComputeMerkleRoot(List<Transaction> transactions)
        {
            if (transactions == null || transactions.Count == 0)
                return _hashingService.ComputeHash("");

            var transactionHashes = transactions
                .Select(t => _hashingService.ComputeHash(t.ToRawString()))
                .ToList();

            while (transactionHashes.Count > 1)
            {
                List<string> newLevel = new List<string>();

                for (int i = 0; i < transactionHashes.Count; i += 2)
                {
                    if (i + 1 < transactionHashes.Count)
                    {
                        newLevel.Add(_hashingService.ComputeHash(transactionHashes[i] + transactionHashes[i + 1]));
                    }
                    else
                    {
                        newLevel.Add(transactionHashes[i]);
                    }
                }

                transactionHashes = newLevel;
            }

            return transactionHashes[0];
        }



        public List<MerkleProofStep>? BuildMerkleProof(List<Transaction> transactions, string txId)
        {
            int index = transactions.FindIndex(t => t.Id == txId);

            if (index == -1)
                return null;

            var hashes = transactions
                .Select(t => _hashingService.ComputeHash(t.ToRawString()))
                .ToList();

            List<MerkleProofStep> proof = new List<MerkleProofStep>();

            while (hashes.Count > 1)
            {
                int siblingIndex = index % 2 == 0
                    ? index + 1
                    : index - 1;

                if (siblingIndex < hashes.Count)
                {
                    proof.Add(new MerkleProofStep(
                        hashes[siblingIndex],
                        siblingIndex < index
                    ));
                }

                List<string> newLevel = new List<string>();

                for (int i = 0; i < hashes.Count; i += 2)
                {
                    if (i + 1 < hashes.Count)
                    {
                        newLevel.Add(_hashingService.ComputeHash(
                            hashes[i] + hashes[i + 1]
                        ));
                    }
                    else
                    {
                        newLevel.Add(hashes[i]);
                    }
                }

                hashes = newLevel;

                index /= 2;
            }

            return proof;
        }



        public bool VerifyMerkleProof(Transaction transaction, List<MerkleProofStep> proof, string expectedRoot)
        {
            string currentHash = _hashingService.ComputeHash(transaction.ToRawString());

            foreach (var step in proof)
            {
                if (step.IsLeft)
                {
                    currentHash = _hashingService.ComputeHash(step.Hash + currentHash);
                }
                else
                {
                    currentHash = _hashingService.ComputeHash(currentHash + step.Hash);
                }
            }

            return currentHash == expectedRoot;
        }
    }
}
