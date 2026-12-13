using System;
using System.Collections.Generic;
using System.Text;

namespace Blockchain.Models
{
    public class Peer
    {
        public string IpAddress { get; set; } = "";
        public int Port { get; set; }
        public string Address => $"{IpAddress}:{Port}";
    }
}
