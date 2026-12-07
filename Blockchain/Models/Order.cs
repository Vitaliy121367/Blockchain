using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Models
{
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public string TransactionId { get; set; }
        public int? TicketNumber { get; set; }

        public Order(int id, decimal price, string transactionId)
        {
            Id = id;
            Price = price;
            TransactionId = transactionId;
            TicketNumber = null;
        }
    }
}
