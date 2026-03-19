using System;
using System.Collections.Generic;
using System.Text;

namespace ChatSupportSystem.Domain.Entities
{
    public class ChatBody
    {
        public required string Subject { get; set; }
        public required List<string> Messages { get; set; }
        public required string EmailAddress { get; set; }
    }
}
