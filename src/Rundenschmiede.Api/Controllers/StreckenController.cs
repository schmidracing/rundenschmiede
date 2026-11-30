using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rundenschmiede.Api.Auth;
using Rundenschmiede.Api.Domain;
using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Api.Controllers;

/// <summary>
/// Strecken für alle Angemeldeten: offizielle und eigene private Strecken (private kommen mit Teil 5A).
/// Vertrag: Shared/Dtos/StammdatenDtos.cs.
/// </summary>
[Route("api/strecken")]
[Authorize]
public class StreckenController(Berechtigungen rechte) : ApiControllerBasis
{
    [HttpGet]
    public async Task<List<StreckeDto>> Liste()
    {
        var liste = await rechte.SichtbareStrecken().ToListAsync();
        return liste.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.Variante)
            .Select(s => StreckenDto.Aus(s, rechte.BenutzerId)).ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StreckeDto>> Lesen(Guid id)
    {
        var s = await rechte.SichtbareStrecken().FirstOrDefaultAsync(s => s.Id == id);
        return s is null ? NichtGefunden("Strecke nicht gefunden.") : StreckenDto.Aus(s, rechte.BenutzerId);
    }
}

internal static class StreckenDto
{
    public static StreckeDto Aus(Strecke s, Guid? ich) =>
        new(s.Id, s.Name, s.Ort, s.Variante, s.LaengeMeter, s.Offiziell,
            !s.Offiziell && ich is not null && s.ErstelltVonId == ich, s.Vorgeschlagen);
}
