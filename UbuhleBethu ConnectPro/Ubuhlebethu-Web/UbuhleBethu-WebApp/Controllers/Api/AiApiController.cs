using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.WebApp.Services.AI;
using UbuhlebethuConnectPro.WebApp.Models;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Collections.Generic;

namespace UbuhlebethuConnectPro.WebApp.Controllers.Api
{
    [ApiController]
    [Route("api/v1/ai")]
    public class AiApiController : ControllerBase
    {
        private readonly IAIService _aiService;

        public AiApiController(IAIService aiService)
        {
            _aiService = aiService;
        }

        public class MaterialEstimateRequest
        {
            public string Materials { get; set; } = string.Empty;
        }

        [HttpPost("estimate-materials")]
        public async Task<IActionResult> EstimateMaterials([FromBody] MaterialEstimateRequest request)
        {
            var quoteReq = new QuoteRequest { ProjectDescription = request.Materials, ProjectType = "Material Estimation" };
            var result = await _aiService.EstimateAsync(quoteReq);
            return Ok(new { suggestion = "Estimated Cost: R " + result.Amount.ToString("N2") + ". Source: " + result.Source });
        }
    }
}
