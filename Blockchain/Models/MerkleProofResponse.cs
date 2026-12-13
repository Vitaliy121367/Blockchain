using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Models
{
    public class MerkleProofResponse
    {
        public bool Found { get; set; }

        public string? Message { get; set; }

        public string? TransactionId { get; set; }

        public Transaction? Transaction { get; set; }

        public int BlockIndex { get; set; }

        public string? MerkleRoot { get; set; }

        public List<MerkleProofStep> Proof { get; set; } = new();
    }
}
