namespace Edubase.AcceptanceTests.Configuration
{
    public class GiasFrontEnd
    {
        public string BaseAddress { get; set; }
        public string HttpAuthModuleCredentials { get; set; }
        public string HttpAuthModuleUserName => HttpAuthModuleCredentials.Split(':')[0];
        public string HttpAuthModulePassword => HttpAuthModuleCredentials.Split(':')[1];
    }
}
