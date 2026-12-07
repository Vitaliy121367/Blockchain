using Blockchain.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Service
{
    public class BalanceService
    {

        public decimal GetBalance(string address, List<Block> chain)
        {
            decimal balance = 0;

            foreach (var block in chain)
            {
                foreach (var transaction in block.Transaction)
                {
                    if (transaction.From == address)
                    {
                        balance -= transaction.Amount;

                        if (!transaction.isCoinBase)
                        {
                            balance -= transaction.Fee;
                        }
                    }

                    if (transaction.To == address)
                    {
                        balance += transaction.Amount;
                    }
                }
            }

            return balance;
        }

        public bool HasSufficientBalance(string address, decimal amount, List<Block> chain, List<Transaction> mempol)
        {
            return GetAvailableBalance(address, chain, mempol) >= amount;
        }
        public decimal GetAvailableBalance(string address, List<Block> chain, List<Transaction> mempol)
        {
            var balance = GetBalance(address, chain);
            foreach (var item in mempol)
            {
                if (item.From == address)
                {
                    balance -= item.Amount+item.Fee;
                }
            }
            return balance;
        }
    }
}
