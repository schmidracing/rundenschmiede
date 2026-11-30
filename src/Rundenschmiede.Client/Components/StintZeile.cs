using Rundenschmiede.Shared.Dtos;

namespace Rundenschmiede.Client.Components;

/// <summary>Ein Stint beim Einteilen (Vorschau oder nachträgliches Bearbeiten). Veränderbar für die Oberfläche.</summary>
public sealed class StintZeile
{
    /// <summary>Bestehender Stint oder null für einen neuen.</summary>
    public Guid? Id { get; set; }
    public int Von { get; set; }
    public int Bis { get; set; }
    public Guid? FahrerId { get; set; }
    public string? Notizen { get; set; }

    public StintEingabeDto AlsEingabe() => new(Id, Von, Bis, FahrerId, Notizen);

    public static StintZeile Aus(StintDto s) => new()
    {
        Id = s.Id, Von = s.VonRunde, Bis = s.BisRunde, FahrerId = s.FahrerBenutzerId, Notizen = s.Notizen
    };
}

/// <summary>Regeln und Bedienschritte für die Stint-Einteilung (wie die API sie prüft).</summary>
public static class StintEinteilungLogik
{
    /// <summary>Prüft die Einteilung. Gibt eine deutsche Fehlermeldung zurück oder null.</summary>
    public static string? Pruefen(IReadOnlyList<StintZeile> stints, IReadOnlyCollection<int> rundennummern)
    {
        if (stints.Count == 0)
            return null;
        if (rundennummern.Count == 0)
            return "Ohne Runden kann es keine Stints geben.";

        var min = rundennummern.Min();
        var max = rundennummern.Max();
        var sortiert = stints.OrderBy(s => s.Von).ToList();
        for (var i = 0; i < sortiert.Count; i++)
        {
            var s = sortiert[i];
            var name = $"Stint {i + 1}";
            if (s.Von > s.Bis)
                return $"{name}: „von Runde“ ({s.Von}) liegt nach „bis Runde“ ({s.Bis}).";
            if (s.Von < min || s.Bis > max)
                return $"{name}: Runden {s.Von}–{s.Bis} liegen nicht innerhalb der Runden {min}–{max}.";
            if (i > 0 && s.Von <= sortiert[i - 1].Bis)
                return $"Stint {i} und Stint {i + 1} überschneiden sich (Runde {s.Von}).";
        }
        return null;
    }

    /// <summary>Sortiert die Stints nach erster Runde.</summary>
    public static void Sortieren(List<StintZeile> stints) => stints.Sort((a, b) => a.Von.CompareTo(b.Von));

    /// <summary>
    /// „Neuer Stint ab Runde X“: teilt den Stint, in dem X liegt. Liegt X in keinem Stint, entsteht ein neuer Stint
    /// von X bis vor den nächsten Stint (bzw. bis zur letzten Runde). Gibt eine Fehlermeldung zurück oder null.
    /// </summary>
    public static string? NeuAb(List<StintZeile> stints, int runde, IReadOnlyCollection<int> rundennummern)
    {
        if (rundennummern.Count == 0)
            return "Es gibt noch keine Runden.";
        var max = rundennummern.Max();
        if (runde < rundennummern.Min() || runde > max)
            return $"Runde {runde} gibt es nicht.";
        if (stints.Any(s => s.Von == runde))
            return $"Mit Runde {runde} beginnt schon ein Stint.";

        var treffer = stints.FirstOrDefault(s => s.Von < runde && runde <= s.Bis);
        if (treffer is not null)
        {
            stints.Add(new StintZeile { Von = runde, Bis = treffer.Bis, FahrerId = treffer.FahrerId });
            treffer.Bis = runde - 1;
        }
        else
        {
            var naechster = stints.Where(s => s.Von > runde).OrderBy(s => s.Von).FirstOrDefault();
            stints.Add(new StintZeile { Von = runde, Bis = naechster is null ? max : naechster.Von - 1 });
        }
        Sortieren(stints);
        return null;
    }

    /// <summary>Legt den Stint mit dem folgenden zusammen (Fahrer und Notizen des ersten bleiben).</summary>
    public static void MitNaechstemZusammenlegen(List<StintZeile> stints, StintZeile stint)
    {
        Sortieren(stints);
        var i = stints.IndexOf(stint);
        if (i < 0 || i + 1 >= stints.Count)
            return;
        stint.Bis = stints[i + 1].Bis;
        stints.RemoveAt(i + 1);
    }

    /// <summary>Stint, zu dem eine Runde gehört (Index ab 0) oder -1.</summary>
    public static int StintIndex(IReadOnlyList<StintZeile> sortiert, int runde)
    {
        for (var i = 0; i < sortiert.Count; i++)
            if (runde >= sortiert[i].Von && runde <= sortiert[i].Bis)
                return i;
        return -1;
    }
}
