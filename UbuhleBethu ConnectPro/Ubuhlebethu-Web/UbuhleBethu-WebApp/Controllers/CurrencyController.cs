using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.WebApp.Services;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    [Authorize]
    public class CurrencyController : Controller
    {
        private readonly ICurrencyService _currency;
        public CurrencyController(ICurrencyService currency) => _currency = currency;

        [HttpGet]
        public IActionResult Index() => View(_currency.Currencies);

        [HttpGet]
        public async Task<IActionResult> Convert(decimal amount, string from = "ZAR", string to = "USD", CancellationToken ct = default)
        {
            try
            {
                return Json(await _currency.ConvertAsync(amount, from, to, ct));
            }
            catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}
