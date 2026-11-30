using System.Net;
using Rundenschmiede.Api.Domain;

namespace Rundenschmiede.Tests.Infrastruktur;

public class GrundgeruestTests
{
    [Fact]
    public async Task Unbekannte_Api_Route_liefert_404()
    {
        using var app = new TestApp();
        var antwort = await app.CreateClient().GetAsync("/api/gibtsnicht");
        Assert.Equal(HttpStatusCode.NotFound, antwort.StatusCode);
    }

    [Fact]
    public async Task Speichern_setzt_Version_und_Loeschen_ist_Soft_Delete()
    {
        using var app = new TestApp();
        var id = Guid.Empty;

        await app.MitDb(async db =>
        {
            var org = new Organisation { Name = "Test" };
            db.Organisationen.Add(org);
            await db.SaveChangesAsync();
            Assert.Equal(1, org.Version);
            id = org.Id;

            org.Name = "Neu";
            await db.SaveChangesAsync();
            Assert.Equal(2, org.Version);

            db.Organisationen.Remove(org);
            await db.SaveChangesAsync();
        });

        await app.MitDb(db =>
        {
            Assert.Null(db.Organisationen.FirstOrDefault(o => o.Id == id));
            var geloescht = Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
                .IgnoreQueryFilters(db.Organisationen).Single(o => o.Id == id);
            Assert.True(geloescht.Geloescht);
            Assert.Equal(3, geloescht.Version);
            return Task.CompletedTask;
        });
    }
}

public class UtcTests
{
    [Fact]
    public async Task DateTime_kommt_als_Utc_aus_der_Datenbank()
    {
        using var app = new TestApp();
        var id = Guid.Empty;
        await app.MitDb(async db =>
        {
            var org = new Organisation { Name = "Utc" };
            db.Organisationen.Add(org);
            await db.SaveChangesAsync();
            id = org.Id;
        });
        await app.MitDb(db =>
        {
            var org = db.Organisationen.Single(o => o.Id == id);
            Assert.Equal(DateTimeKind.Utc, org.GeaendertAm.Kind);
            return Task.CompletedTask;
        });
    }
}
