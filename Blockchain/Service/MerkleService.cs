using Blockchain.Models;
using System;
using System.Collections.Generic;
using System.Text;


namespace Blockchain.Service
{
    public class MerkleService
    {
        private readonly HashingService _hashingService = new HashingService();
        public string ComputeMerkleRoot(List<Transaction> transactions)
        {
            if (transactions == null || transactions.Count == 0)
            {
                return _hashingService.ComputeHash("");
            }
            var transactionHeashes = transactions.Select(t => _hashingService.ComputeHash(t.ToRawString())).ToList();
            while (transactionHeashes.Count > 1)
            {
                List<string> newLevel = new List<string>();
                for (int i = 0; i < transactionHeashes.Count; i += 2)
                {
                    if (i + 1 < transactionHeashes.Count)
                    {
                        newLevel.Add(_hashingService.ComputeHash(transactionHeashes[i] + transactionHeashes[i + 1]));
                    }
                    else
                    {
                        newLevel.Add(transactionHeashes[i]);
                    }
                }
                transactionHeashes = newLevel;
            }
            return transactionHeashes[0];
        }
    }
}
