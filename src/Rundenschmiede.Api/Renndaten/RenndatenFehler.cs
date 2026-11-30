using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Rundenschmiede.Api.Renndaten;

/// <summary>
/// Fachlicher Fehler aus dem <see cref="RenndatenDienst"/> bzw. den Renndaten-Controllern
/// (400 ungültig, 403 keine Rechte, 404 nicht gefunden/nicht sichtbar, 409 Konflikt) mit deutscher Meldung.
/// <see cref="RenndatenFehlerFilter"/> macht daraus eine ProblemDetails-Antwort.
/// </summary>
public sealed class RenndatenFehler(int status, string meldung) : Exception(meldung)
{
    public int Status { get; } = status;

    public static RenndatenFehler Ungueltig(string meldung) => new(StatusCodes.Status400BadRequest, meldung);
    public static RenndatenFehler Verboten(string meldung = "Dafür fehlen dir die Rechte.") => new(StatusCodes.Status403Forbidden, meldung);
    public static RenndatenFehler NichtGefunden(string meldung = "Nicht gefunden.") => new(StatusCodes.Status404NotFound, meldung);
    public static RenndatenFehler Konflikt(string meldung) => new(StatusCodes.Status409Conflict, meldung);
}

/// <summary>Wandelt <see cref="RenndatenFehler"/> in ProblemDetails um (Meldung in Title und Detail, wie ApiControllerBasis).</summary>
public sealed class RenndatenFehlerFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not RenndatenFehler f) return;
        var fabrik = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var pd = fabrik.CreateProblemDetails(context.HttpContext, f.Status, title: f.Message, detail: f.Message);
        context.Result = new ObjectResult(pd) { StatusCode = f.Status };
        context.ExceptionHandled = true;
    }
}
