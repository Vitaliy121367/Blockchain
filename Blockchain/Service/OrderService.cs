using Blockchain.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Service
{
    public class OrderService
    {
        private int _ticketNumber = 1;

        public string CheckOrder(BlockChain blockChain, Order order)
        {
            bool isConfirmed = blockChain.Chain.SelectMany(block => block.Transaction).Any(transaction => transaction.Id == order.TransactionId);

            if (isConfirmed)
            {
                if (order.TicketNumber == null)
                    order.TicketNumber = _ticketNumber++;

                return $"Paid. Number of ticket: {order.TicketNumber}";
            }

            bool isPending = blockChain.Mempool.Pending.Any(transaction => transaction.Id == order.TransactionId);

            if (isPending)
                return "Pending confirmation";

            return "Payment not found";
        }
    }
}
