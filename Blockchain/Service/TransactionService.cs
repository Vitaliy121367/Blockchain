using Blockchain.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Service
{
    public class TransactionService
    {
        private readonly WalletService _walletService = new WalletService();
        private readonly BalanceService _balanceService = new BalanceService();
        public Transaction? CreateTransaction(string from, string to, decimal amount, decimal fee, Wallet wallet)
        {
            var tx = new Transaction(from, to, amount, wallet.PublicKey, fee);
            tx.Signature = wallet.Sign(tx.GetDataToSign());

            var valid = ValidTransaction(tx);

            if (!valid.isValid)
            {
                Console.WriteLine(valid.errorMessage);
                return null;
            }

            return tx;
        }

        public (bool isValid, string errorMessage) ValidTransaction(Transaction transaction)
        {
            if (transaction.isCoinBase)
            {
                return (true, string.Empty);
            }
            if (string.IsNullOrWhiteSpace(transaction.From))
            {
                return (false, $"Sender is required transaction {transaction.Id}");
            }

            if (string.IsNullOrWhiteSpace(transaction.To))
            {
                return (false, $"Recipient is required transaction {transaction.Id}");
            }

            if (transaction.Amount <= 0)
            {
                return (false, $"Transaction amount must be greater than zero transaction {transaction.Id}");
            }

            if (transaction.PublicKey == null || transaction.PublicKey.Length == 0)
            {
                return (false, $"Public key is null");
            }

            if (transaction.Signature == null || transaction.Signature.Length == 0)
            {
                return (false, $"Signature is null");
            }

            if (!_walletService.VerifySignature(transaction.GetDataToSign(), transaction.Signature, transaction.PublicKey))
            {
                return (false, $"Invalid Signature");
            }
            if (_walletService.GetAddress(transaction.PublicKey) != transaction.From)
            {
                return (false, "Public key does not belong to sender");
            }
            if (!_walletService.IsValidAddress(transaction.From))
            {
                return (false, $"Invalid sender address {transaction.From}");
            }
            if (!_walletService.IsValidAddress(transaction.To))
            {
                return (false, $"Invalid recipient address {transaction.To}");
            }
            if (_walletService.GetAddress(transaction.PublicKey) != transaction.From)
            {
                return (false, $"Public key does not match sender address {transaction.From}");
            }
            if (transaction.Fee < 0)
            {
                return (false, $"Transaction fee cannot be negative {transaction.Fee}");
            }
            if (transaction.Fee > decimal.MaxValue - transaction.Amount)
            {
                return (false, $"Transaction amount and fee exceed maximum value {decimal.MaxValue}");
            }

            return (true, string.Empty);
        }

        public (bool isValid, string errorMessage) ValidBalance(Transaction? transaction, List<Block> chain, List<Transaction> mempool)
        {
            if (transaction == null)
                return (false, "Transaction cannot be null.");

            var validation = ValidTransaction(transaction);

            if (!validation.isValid)
                return validation;

            if (transaction.isCoinBase)
                return (true, string.Empty);

            decimal transactionCost = transaction.Amount + transaction.Fee;

            decimal availableBalance = _balanceService.GetAvailableBalance(
                transaction.From,
                chain,
                mempool
            );

            if (availableBalance < transactionCost)
                return (false, "Insufficient balance.");

            return (true, string.Empty);
        }

        public (bool isValid, string errorMessage) ValidTransactionBalance(Transaction transaction, List<Block> chain, List<Transaction> mempol)
        {
            var validationResult = ValidTransaction(transaction);
            if (!validationResult.isValid)
            {
                return validationResult;
            }

            if (!_balanceService.HasSufficientBalance(transaction.From, transaction.Amount + transaction.Fee, chain, mempol))
            {
                return (false, $"Insufficient balance for transaction {transaction.Id}");
            }
            return (true, string.Empty);
        }
    }
}
