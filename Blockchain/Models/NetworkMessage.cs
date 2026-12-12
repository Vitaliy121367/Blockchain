using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace Blockchain.Models
{
    public class NetworkMessage
    {
        public string Type { get; set; }
        public JsonElement Data { get; set; }
    }
}
