namespace UbuhlebethuConnectPro.WebApp.Options
{
    public class GeminiOptions
    {
        public const string Section = "Gemini";
        public string? ApiKey { get; set; }
        public string Model { get; set; } = "gemini-3.8-flash";
        /// <summary>NFR-06: fall back within 3 seconds if the AI service is slow or unavailable.</summary>
        public int TimeoutSeconds { get; set; } = 3;
    }

    public class JwtOptions
    {
        public const string Section = "Jwt";
        public string Key { get; set; } = string.Empty;
        public string Issuer { get; set; } = "UbuhlebethuConnectPro";
        public string Audience { get; set; } = "UbuhlebethuConnectPro.Clients";
        public int ExpiryMinutes { get; set; } = 60;
    }

    public class StorageOptions
    {
        public const string Section = "Storage";
        public string UploadPath { get; set; } = "App_Data/uploads";
        public long MaxPhotoBytes { get; set; } = 5 * 1024 * 1024;
    }
}

