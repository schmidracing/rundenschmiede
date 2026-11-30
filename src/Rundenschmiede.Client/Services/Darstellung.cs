namespace Rundenschmiede.Client.Services;

/// <summary>Hell-/Dunkel-Modus. Die Wahl wird im localStorage gespeichert, sonst gilt die Systemeinstellung.</summary>
public sealed class Darstellung(LokalerSpeicher speicher)
{
    private const string Schluessel = "dunkel";

    public bool Dunkel { get; private set; }

    public event Action? Geaendert;

    /// <summary>Beim Start: gespeicherte Wahl laden, sonst Systemeinstellung übernehmen.</summary>
    public async Task InitialisierenAsync(Func<Task<bool>> systemDunkel)
    {
        var gespeichert = await speicher.LesenAsync(Schluessel);
        bool dunkel;
        if (bool.TryParse(gespeichert, out var wert))
            dunkel = wert;
        else
        {
            try { dunkel = await systemDunkel(); }
            catch { dunkel = false; }
        }

        if (dunkel != Dunkel)
        {
            Dunkel = dunkel;
            Geaendert?.Invoke();
        }
    }

    public async Task UmschaltenAsync()
    {
        Dunkel = !Dunkel;
        Geaendert?.Invoke();
        await speicher.SchreibenAsync(Schluessel, Dunkel.ToString());
    }
}
