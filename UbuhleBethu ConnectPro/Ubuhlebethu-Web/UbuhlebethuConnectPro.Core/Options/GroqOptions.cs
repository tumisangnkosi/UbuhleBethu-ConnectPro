namespace UbuhlebethuConnectPro.WebApp.Options
{
    public class GroqOptions
    {
        public const string Section = "Groq";
        public string? ApiKey { get; set; }
        public string Model { get; set; } = "llama3-8b-8192";
    }
}
