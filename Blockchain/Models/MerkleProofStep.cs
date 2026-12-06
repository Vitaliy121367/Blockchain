using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Models
{
    public class MerkleProofStep
    {
        public string Hash { get; set; }
        public bool IsLeft { get; set; }

        public MerkleProofStep(string hash, bool isLeft)
        {
            Hash = hash;
            IsLeft = isLeft;
        }
    }
}
