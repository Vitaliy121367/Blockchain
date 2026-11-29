using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Blockchain.Service;

namespace Blockchain.Models
{
    public class Mempool
    {
        private readonly List<Transaction> _transactions;
        private readonly TransactionService _transactionService;

        public Mempool(TransactionService transactionService)
        {
            _transactions = new List<Transaction>();
            _transactionService = transactionService;
        }

        public int Count => _transactions.Count;

        public IReadOnlyList<Transaction> Pending => _transactions.AsReadOnly();

        public (bool isValid, string errorMessage) AddTransaction(Transaction transaction)
        {
            ClearExpiredTransactions();
            var validationResult = _transactionService.ValidTransaction(transaction);
            if (!validationResult.isValid)
            {
                return (false, validationResult.errorMessage);
            }
            if (_transactions.Any(t=>t.Id==transaction.Id))
            {
                return (false, "Transaction already exists in the mempool.");
            }
            _transactions.Add(transaction);
            return (true, null);
        }
        public List<Transaction> PeekTransactions(int max)
        {
            ClearExpiredTransactions();
            List<Transaction> peekTransactions = new List<Transaction>();
            HashSet<string> senders = new HashSet<string>();

            if (_transactions.Count == 0 || max <= 0)
                return peekTransactions;

            foreach (var item in _transactions)
            {
                if (senders.Add(item.From))
                {
                    peekTransactions.Add(item);
                }

                if (peekTransactions.Count >= max)
                    break;
            }

            foreach (var item in _transactions)
            {
                if (peekTransactions.Count == max)
                    break;

                if (!peekTransactions.Contains(item))
                {
                    peekTransactions.Add(item);
                }
            }

            return peekTransactions;
        }
        public void RemoveTransaction(List<Transaction> transactions)
        {
            var idsToRemove = new HashSet<string>(transactions.Select(t => t.Id));
            _transactions.RemoveAll(t => idsToRemove.Contains(t.Id));
        }

        public void ClearExpiredTransactions()
        {
            List<Transaction> oldTransactions = _transactions.Where(t => DateTime.UtcNow - t.Timestamp > TimeSpan.FromSeconds(60)).ToList();
            RemoveTransaction(oldTransactions);
        }
    }
}
