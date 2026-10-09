using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace UbuhlebethuConnectPro.WebApp.Handlers
{
    public class JwtHandler : DelegatingHandler
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public JwtHandler(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_httpContextAccessor.HttpContext != null)
            {
                var token = await _httpContextAccessor.HttpContext.GetTokenAsync("jwt_token");
                
                if (string.IsNullOrEmpty(token))
                {
                    token = _httpContextAccessor.HttpContext.Session.GetString("JwtToken");
                }

                if (!string.IsNullOrEmpty(token))
                {
                    request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                }
            }
            
            int maxRetries = 5;
            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    return await base.SendAsync(request, cancellationToken);
                }
                catch (System.Net.Http.HttpRequestException ex) when (ex.InnerException is System.Net.Sockets.SocketException && i < maxRetries - 1)
                {
                    // If the API is still starting up (EF migrations), wait 2 seconds and retry.
                    await Task.Delay(2000, cancellationToken);
                }
            }
            
            return await base.SendAsync(request, cancellationToken);
        }
    }
}
