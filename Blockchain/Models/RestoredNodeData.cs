using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Models
{
    public class RestoredNodeData
    {
        public List<Wallet> Wallets { get; set; } = new();
        public string? ActiveWalletAddress { get; set; }
        public List<Peer> Peers { get; set; } = new();
    }
}
