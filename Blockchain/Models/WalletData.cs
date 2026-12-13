using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Models
{
    public class WalletData
    {
        public string Name { get; set; } = "";
        public string Address { get; set; } = "";
        public byte[]? PublicKey { get; set; }
        public byte[]? PrivateKey { get; set; }
    }
}
