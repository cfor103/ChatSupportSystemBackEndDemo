namespace ChatSupportSystem.Model
{
    public class ChatRequest
    {
        public required string Subject { get; set; }
        public required string Message { get; set; }
        public required string EmailAddress { get; set; }
    }
}
