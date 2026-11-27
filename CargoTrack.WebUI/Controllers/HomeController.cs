using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using CargoTrack.WebUI.Middlewares;
using CargoTrack.WebUI.Models;

namespace CargoTrack.WebUI.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // GlobalExceptionMiddleware isteği buraya yeniden çalıştırır; hata özeti HttpContext.Items'ta gelir.
    // Biri adresi elle yazarsa (özet yok) varsayılan genel mesaj gösterilir.
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        var model = new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier };

        if (HttpContext.Items[GlobalExceptionMiddleware.ErrorItemKey] is ErrorDetails error)
        {
            model.StatusCode = error.StatusCode;
            model.Message = error.Message;
            model.RequestId = error.TraceId;
        }

        Response.StatusCode = model.StatusCode;
        return View(model);
    }
}
