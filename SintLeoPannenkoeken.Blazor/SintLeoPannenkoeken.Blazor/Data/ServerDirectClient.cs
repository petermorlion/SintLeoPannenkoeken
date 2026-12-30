using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using SintLeoPannenkoeken.Blazor.Client.Pages;
using SintLeoPannenkoeken.Blazor.Client.Server;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts.Rapporten;
using SintLeoPannenkoeken.Blazor.External.Geocoding;
using SintLeoPannenkoeken.Blazor.External.RouteXL;
using SintLeoPannenkoeken.Blazor.External.SintLeoWebsite;
using SintLeoPannenkoeken.Blazor.Models;
using System.Globalization;

namespace SintLeoPannenkoeken.Blazor.Data
{
    /// <summary>
    /// Direct access to server data. To be used in the server-side Blazor application.
    /// </summary>
    public class ServerDirectClient : IServerData
    {
        private readonly ILogger<ServerDirectClient> _logger;
        private readonly IDbContextFactory<ApplicationDbContext> _dbContextFactory;
        private readonly UsersService _usersService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly HereGeocodingService _hereGeoCodingService;
        private readonly RouteXLService _routeXLService;
        private readonly OnlineOrderImporter _onlineOrderImporter;

        public ServerDirectClient(ILogger<ServerDirectClient> logger,
            IDbContextFactory<ApplicationDbContext> dbContextFactory,
            UsersService usersService, IHttpContextAccessor httpContextAccessor,
            HereGeocodingService hereGeoCodingService,
            RouteXLService routeXLService,
            OnlineOrderImporter onlineOrderImporter)
        {
            _logger = logger;
            _dbContextFactory = dbContextFactory;
            _usersService = usersService;
            _httpContextAccessor = httpContextAccessor;
            _hereGeoCodingService = hereGeoCodingService;
            _routeXLService = routeXLService;
            _onlineOrderImporter = onlineOrderImporter;
        }

        public async Task<IList<GebruikerDto>> GetGebruikers()
        {
            return await _usersService.GetGebruikers();
        }

        public async Task<IList<LidDto>> GetLeden()
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var leden = await dbContext
                .Leden
                .AsNoTracking()
                .Include(lid => lid.Tak)
                .OrderBy(lid => lid.Achternaam)
                .ToListAsync();

                var lidDtos = leden == null
                    ? new List<LidDto>()
                    : leden.Select(lid => new LidDto(
                        lid.Achternaam,
                        lid.Voornaam,
                        lid.Functie,
                        lid.Tak?.Naam ?? "Onbekend",
                        lid.Id
                    )).ToList();

                return lidDtos;
            }
        }

        public async Task<IList<ScoutsjaarDto>> GetScoutsjaren()
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var scoutsjaren = await dbContext
                .Scoutsjaren
                .AsNoTracking()
                .OrderByDescending(scoutsjaar => scoutsjaar.Begin)
                .ToListAsync();

                var scoutsjaarDtos = scoutsjaren == null
                    ? new List<ScoutsjaarDto>()
                    : scoutsjaren.Select(scoutsjaar => new ScoutsjaarDto(
                        scoutsjaar.Begin,
                        scoutsjaar.PannenkoekenPerPak,
                        (ScoutsjaarStatusDto)scoutsjaar.Status,
                        scoutsjaar.Id)).ToList();

                return scoutsjaarDtos;
            }
        }

        public async Task<StraatDto> CreateStraat(StraatDto straatDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var straat = new Straat(straatDto.Naam, straatDto.Gemeente)
                {
                    PostNummer = straatDto.PostNummer,
                    Omschrijving = straatDto.Omschrijving,
                    Nummer = straatDto.Nummer,
                    ZoneId = straatDto.ZoneId
                };

                dbContext.Straten.Add(straat);

                await dbContext.SaveChangesAsync();

                var zoneNaam = (await dbContext.Zones.SingleAsync(z => z.Id == straat.ZoneId)).Naam;

                return new StraatDto
                {
                    Id = straat.Id,
                    Naam = straat.Naam,
                    PostNummer = straat.PostNummer,
                    Gemeente = straat.Gemeente,
                    Omschrijving = straat.Omschrijving,
                    ZoneId = straat.ZoneId,
                    ZoneNaam = zoneNaam,
                    Nummer = straat.Nummer
                };
            }
        }

        public async Task<IList<StraatDto>> GetStraten()
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var straten = await dbContext
                .Straten
                .AsNoTracking()
                .Include(straat => straat.Zone)
                .OrderBy(straat => straat.Naam)
                .ToListAsync();

                var straatDtos = straten == null
                    ? new List<StraatDto>()
                    : straten.Select(straat => new StraatDto
                    {
                        Id = straat.Id,
                        Naam = straat.Naam,
                        PostNummer = straat.PostNummer,
                        Gemeente = straat.Gemeente,
                        Omschrijving = straat.Omschrijving,
                        ZoneId = straat.ZoneId,
                        ZoneNaam = straat.Zone?.Naam ?? "",
                        Nummer = straat.Nummer
                    }).ToList();

                return straatDtos;
            }
        }

        public async Task<IList<ChauffeurDto>> GetChauffeurs(int scoutsjaar)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var chauffeurs = await dbContext
                    .Bestuurders
                    .AsNoTracking()
                    .OrderBy(bestuurder => bestuurder.Achternaam)
                    .ToListAsync();

                var scoutsjaarModel = dbContext.Scoutsjaren.AsNoTracking().Single(sj => sj.Begin == scoutsjaar);

                var bestellingenPerZone = dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Include(sj => sj.Bestellingen.Where(b => b.DeletedOn == null))
                    .ThenInclude(b => b.Straat)
                    .Single(sj => sj.Begin == scoutsjaar)
                    .Bestellingen
                    .Where(b => b.DeletedOn == null)
                    .GroupBy(b => b.Straat.ZoneId)
                    .ToDictionary(group => group.Key, group => group.ToList());

                var zonesPerChauffeur = dbContext.Rondes
                    .AsNoTracking()
                    .Where(r => r.ScoutsjaarId == scoutsjaarModel.Id)
                    .ToList()
                    .GroupBy(r => r.BestuurderId, r => r.ZoneId)
                    .ToDictionary(group => group.Key, group => group.ToList());

                var chauffeurDtos = chauffeurs == null
                    ? new List<ChauffeurDto>()
                    : chauffeurs.Select(chauffeur =>
                    {
                        var aantalPakken = 0;
                        var aantalBestellingen = 0;
                        var zonesForChauffeur = zonesPerChauffeur.ContainsKey(chauffeur.Id) ? zonesPerChauffeur[chauffeur.Id] : new List<int>();
                        foreach (var zoneId in zonesForChauffeur)
                        {
                            var bestellingenForZone = bestellingenPerZone.ContainsKey(zoneId) ? bestellingenPerZone[zoneId] : new List<Bestelling>();
                            aantalPakken += bestellingenForZone.Sum(x => x.AantalPakken);
                            aantalBestellingen += bestellingenForZone.Count;
                        }

                        return new ChauffeurDto
                        {
                            Id = chauffeur.Id,
                            Voornaam = chauffeur.Voornaam,
                            Achternaam = chauffeur.Achternaam,
                            AantalBestellingen = aantalBestellingen,
                            AantalPakken = aantalPakken
                        };
                    }).ToList();

                return chauffeurDtos;
            }
        }

        public async Task<ChauffeurDto> GetChauffeur(int scoutsjaar, int chauffeurId)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var chauffeur = await dbContext
                    .Bestuurders
                    .AsNoTracking()
                    .SingleOrDefaultAsync(x => x.Id == chauffeurId);

                if (chauffeur == null)
                {
                    return null;
                }

                var data = await dbContext
                    .Scoutsjaren
                    .Include(sj => sj.Bestellingen.Where(b => b.DeletedOn == null))
                    .ThenInclude(b => b.Straat)
                    .Include(sj => sj.Rondes)
                    .SingleOrDefaultAsync(sj => sj.Begin == scoutsjaar);

                var bestellingenPerZone = data
                    .Bestellingen
                    .Where(b => b.DeletedOn == null)
                    .GroupBy(b => b.Straat.ZoneId)
                    .ToDictionary(group => group.Key, group => group.ToList());

                var zonesPerChauffeur = data
                    .Rondes
                    .GroupBy(r => r.BestuurderId, r => r.ZoneId)
                    .ToDictionary(group => group.Key, group => group.ToList());

                var aantalPakken = 0;
                var aantalBestellingen = 0;
                var zonesForChauffeur = zonesPerChauffeur.ContainsKey(chauffeur.Id) ? zonesPerChauffeur[chauffeur.Id] : new List<int>();
                foreach (var zoneId in zonesForChauffeur)
                {
                    var bestellingenForZone = bestellingenPerZone.ContainsKey(zoneId) ? bestellingenPerZone[zoneId] : new List<Bestelling>();
                    aantalPakken += bestellingenForZone.Sum(x => x.AantalPakken);
                    aantalBestellingen += bestellingenForZone.Count;
                }

                return new ChauffeurDto
                {
                    Id = chauffeur.Id,
                    Voornaam = chauffeur.Voornaam,
                    Achternaam = chauffeur.Achternaam,
                    AantalBestellingen = aantalBestellingen,
                    AantalPakken = aantalPakken
                };
            }
        }

        public async Task DeleteRonde(int rondeId)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                await dbContext.Rondes.Where(s => s.Id == rondeId).ExecuteDeleteAsync();
                await dbContext.SaveChangesAsync();
            }
        }

        public async Task UpdateScoutsjaar(ScoutsjaarDto scoutsjaarDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var scoutsjaar = await dbContext
                .Scoutsjaren
                .FirstOrDefaultAsync(s => s.Begin == scoutsjaarDto.Begin);

                if (scoutsjaar == null)
                {
                    scoutsjaar = new Scoutsjaar(scoutsjaarDto.Begin, scoutsjaarDto.PannenkoekenPerPak);
                    dbContext.Scoutsjaren.Add(scoutsjaar);
                }
                else
                {
                    scoutsjaar.PannenkoekenPerPak = scoutsjaarDto.PannenkoekenPerPak;
                    scoutsjaar.Status = (ScoutsjaarStatus)scoutsjaarDto.Status;
                }

                await dbContext.SaveChangesAsync();
            }
        }

        public async Task<IList<BestellingDto>> GetBestellingen(int begin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var bestellingen = (await dbContext.Scoutsjaren
                 .AsNoTracking()
                 .Include(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                 .ThenInclude(bestelling => bestelling.Straat)
                 .ThenInclude(straat => straat.Zone)
                 .Include(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                 .ThenInclude(bestelling => bestelling.Lid)
                 .ThenInclude(lid => lid.Tak)
                 .SingleOrDefaultAsync(scoutsjaar => scoutsjaar.Begin == begin))
                 ?.Bestellingen
                 ?.Where(bestelling => bestelling.DeletedOn == null)
                 ?.OrderByDescending(bestelling => bestelling.BestellingNummer)
                 ?.ToList();

                var bestellingenDtos = bestellingen == null
                    ? new List<BestellingDto>()
                    : bestellingen.Select(bestelling => new BestellingDto
                    {
                        Id = bestelling.Id,
                        BestellingNummer = bestelling.BestellingNummer,
                        OnlineBestellingId = bestelling.OnlineBestellingId,
                        Naam = bestelling.Naam,
                        AantalPakken = bestelling.AantalPakken,
                        Telefoon = bestelling.Telefoon,
                        Opmerkingen = bestelling.Opmerkingen,
                        Betaald = bestelling.Betaald,
                        Geleverd = bestelling.Geleverd,
                        Lid = new LidDto
                        (
                            bestelling.Lid.Achternaam,
                            bestelling.Lid.Voornaam,
                            bestelling.Lid.Functie,
                            bestelling.Lid.Tak.Naam,
                            bestelling.Lid.Id
                        ),
                        Straat = new StraatDto
                        {
                            Id = bestelling.Straat.Id,
                            Naam = bestelling.Straat.Naam,
                            PostNummer = bestelling.Straat.PostNummer,
                            Gemeente = bestelling.Straat.Gemeente,
                            Omschrijving = bestelling.Straat.Omschrijving,
                            Nummer = bestelling.Straat.Nummer,
                            ZoneId = bestelling.Straat.ZoneId,
                            ZoneNaam = bestelling.Straat.Zone?.Naam ?? ""
                        },
                        Nummer = bestelling.Nummer,
                        Bus = bestelling.Bus
                    }).ToList();

                return bestellingenDtos;
            }
        }

        public async Task UpdateBestelling(UpdateBestellingDto bestellingDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var bestelling = await dbContext.Bestellingen.SingleOrDefaultAsync(bestelling => bestelling.Id == bestellingDto.Id && bestelling.DeletedOn == null);
                if (bestelling == null)
                {
                    return;
                }

                var takId = (await dbContext.Leden.SingleAsync(lid => lid.Id == bestellingDto.LidId)).TakId;

                bestelling.Naam = bestellingDto.Naam;
                bestelling.AantalPakken = bestellingDto.AantalPakken;
                bestelling.Telefoon = bestellingDto.Telefoon != null ? bestellingDto.Telefoon : "";
                bestelling.Opmerkingen = bestellingDto.Opmerkingen != null ? bestellingDto.Opmerkingen : "";
                bestelling.Betaald = bestellingDto.Betaald;
                bestelling.Geleverd = bestellingDto.Geleverd;
                bestelling.LidId = bestellingDto.LidId;
                bestelling.TakId = takId;
                bestelling.StraatId = bestellingDto.StraatId;
                bestelling.Nummer = bestellingDto.Nummer;
                bestelling.Bus = bestellingDto.Bus;

                await dbContext.SaveChangesAsync();
            }
        }

        public async Task UpdateLid(LidDto lidDto)
        {
            if (!lidDto.Id.HasValue)
            {
                throw new ArgumentException("Lid ID must be provided for update.");
            }

            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var lid = await dbContext
                        .Leden
                        .Include(l => l.Tak)
                        .FirstOrDefaultAsync(s => s.Id == lidDto.Id.Value);

                if (lid == null)
                {
                    throw new ArgumentException($"Lid with ID {lidDto.Id.Value} not found.");
                }

                lid.Voornaam = lidDto.Voornaam;
                lid.Achternaam = lidDto.Achternaam;
                lid.Functie = lidDto.Functie;

                await dbContext.SaveChangesAsync();
            }
        }

        public async Task<IList<TakDto>> GetTakken()
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var takken = await dbContext
                .Takken
                .AsNoTracking()
                .OrderBy(tak => tak.Id)
                .ToListAsync();

                var takDtos = takken == null
                    ? new List<TakDto>()
                    : takken.Select(tak => new TakDto(
                        tak.Id,
                        tak.Naam)).ToList();

                return takDtos;
            }
        }

        public async Task<LidDto> CreateLid(NewLidDto lidDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var lid = new Lid(lidDto.Voornaam, lidDto.Achternaam);
                lid.Functie = lidDto.Functie;
                lid.TakId = lidDto.TakId;
                dbContext.Leden.Add(lid);

                await dbContext.SaveChangesAsync();

                lid = await dbContext
                    .Leden
                    .Include(l => l.Tak)
                    .FirstAsync(l => l.Id == lid.Id);

                return new LidDto(lid.Achternaam, lid.Voornaam, lid.Functie, lid.Tak.Naam, lid.Id);
            }
        }

        public async Task<BestellingDto> CreateBestelling(NewBestellingDto bestellingDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var takId = (await dbContext.Leden.SingleAsync(lid => lid.Id == bestellingDto.LidId)).TakId;

                var bestelling = new Bestelling(bestellingDto.Naam, bestellingDto.AantalPakken);
                bestelling.Telefoon = bestellingDto.Telefoon ?? "";
                bestelling.Opmerkingen = bestellingDto.Opmerkingen ?? "";
                bestelling.Betaald = bestellingDto.Betaald;
                bestelling.Geleverd = bestellingDto.Geleverd;
                bestelling.LidId = bestellingDto.LidId;
                bestelling.TakId = takId;
                bestelling.StraatId = bestellingDto.StraatId;
                bestelling.Nummer = bestellingDto.Nummer ?? "";
                bestelling.Bus = bestellingDto.Bus ?? "";
                bestelling.IngaveDatum = DateTime.UtcNow;
                bestelling.ScoutsjaarId = bestellingDto.ScoutsjaarId;

                var lastBestelling = await dbContext.Bestellingen
                    .Where(b => b.ScoutsjaarId == bestellingDto.ScoutsjaarId && b.DeletedOn == null)
                    .OrderByDescending(b => b.Id)
                    .FirstOrDefaultAsync();

                // I totally realize this could lead to duplicate bestellingNummers, but the chances are slim
                // because only about 2 users (maximum) will be active at the same time.
                var bestellingNummer = lastBestelling != null ? lastBestelling.BestellingNummer + 1 : 1;
                bestelling.BestellingNummer = bestellingNummer;

                dbContext.Bestellingen.Add(bestelling);

                await dbContext.SaveChangesAsync();

                bestelling = await dbContext.Bestellingen
                    .Include(b => b.Tak)
                    .Include(b => b.Lid)
                    .Include(b => b.Straat)
                    .ThenInclude(s => s.Zone)
                    .SingleAsync(b => b.Id == bestelling.Id && b.DeletedOn == null);

                if (bestelling.StraatId != 120)
                {
                    var geocodes = await _hereGeoCodingService.GetGeocode(bestelling.Straat.Naam, bestelling.Nummer, bestelling.Straat.Zone?.PostNummer.ToString() ?? "", bestelling.Straat.Zone.Gemeente);
                    var geocode = geocodes.Items.FirstOrDefault();
                    if (geocode != null)
                    {
                        bestelling.Latitude = geocode.Position.Lat;
                        bestelling.Longitude = geocode.Position.Lng;
                        await dbContext.SaveChangesAsync();
                    }
                }

                return new BestellingDto
                {
                    Id = bestelling.Id,
                    BestellingNummer = bestelling.BestellingNummer,
                    Naam = bestelling.Naam,
                    AantalPakken = bestelling.AantalPakken,
                    Telefoon = bestelling.Telefoon,
                    Opmerkingen = bestelling.Opmerkingen,
                    Betaald = bestelling.Betaald,
                    Geleverd = bestelling.Geleverd,
                    Lid = new LidDto(bestelling.Lid.Achternaam, bestelling.Lid.Voornaam, bestelling.Lid.Functie, bestelling.Lid.Tak?.Naam ?? "Onbekend", bestelling.Lid.Id),
                    Straat = new StraatDto
                    {
                        Id = bestelling.Straat.Id,
                        Naam = bestelling.Straat.Naam,
                        PostNummer = bestelling.Straat.PostNummer,
                        Gemeente = bestelling.Straat.Gemeente,
                        Omschrijving = bestelling.Straat.Omschrijving,
                        Nummer = bestelling.Straat.Nummer,
                        ZoneId = bestelling.Straat.ZoneId,
                        ZoneNaam = bestelling.Straat.Zone?.Naam ?? ""
                    },
                    Nummer = bestelling.Nummer,
                    Bus = bestelling.Bus
                };
            }
        }

        public async Task<IList<StreefcijferDto>> GetStreefcijfers(int jaar)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var scoutsjaar = await dbContext.Scoutsjaren
                                        .AsNoTracking()
                                        .Include(scoutsjaar => scoutsjaar.StreefCijfers)
                                        .ThenInclude(streefCijfer => streefCijfer.Tak)
                                        .SingleOrDefaultAsync(scoutsjaar => scoutsjaar.Begin == jaar);

                var streefCijfers = scoutsjaar
                    ?.StreefCijfers
                    ?.ToList();

                if (streefCijfers == null)
                {
                    return new List<StreefcijferDto>();
                }

                return streefCijfers.Select(x => new StreefcijferDto
                {
                    Id = x.Id,
                    TakId = x.TakId,
                    TakNaam = x.Tak?.Naam ?? "Onbekend",
                    Aantal = x.Aantal,
                    ScoutsjaarId = scoutsjaar.Id
                }).ToList();
            }
        }

        public async Task<StreefcijferDto> CreateStreefcijfer(StreefcijferDto streefcijferDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var scoutsjaar = await dbContext
                    .Scoutsjaren
                    .Include(s => s.StreefCijfers)
                    .FirstOrDefaultAsync(s => s.Id == streefcijferDto.ScoutsjaarId);

                var existingStreefcijfer = scoutsjaar?.StreefCijfers.FirstOrDefault(sc => sc.TakId == streefcijferDto.TakId);

                if (existingStreefcijfer != null)
                {
                    throw new ArgumentException($"Er bestaat al een streefcijfer voor deze tak en scoutsjaar.");
                }

                var streefcijfer = new StreefCijfer
                {
                    TakId = streefcijferDto.TakId,
                    Aantal = streefcijferDto.Aantal
                };

                scoutsjaar.StreefCijfers.Add(streefcijfer);

                await dbContext.SaveChangesAsync();

                streefcijfer = await dbContext
                    .StreefCijfers
                    .Include(sc => sc.Tak)
                    .FirstAsync(sc => sc.Id == streefcijfer.Id);

                return new StreefcijferDto
                {
                    Id = streefcijfer.Id,
                    TakId = streefcijfer.TakId,
                    TakNaam = streefcijfer.Tak?.Naam ?? "Onbekend",
                    Aantal = streefcijfer.Aantal,
                    ScoutsjaarId = scoutsjaar.Id
                };
            }
        }

        public async Task UpdateStreefcijfer(StreefcijferDto streefcijferDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var streefcijfer = await dbContext
                        .StreefCijfers
                        .Include(l => l.Tak)
                        .FirstOrDefaultAsync(s => s.Id == streefcijferDto.Id);

                if (streefcijfer == null)
                {
                    throw new ArgumentException($"Lid with ID {streefcijferDto.Id} not found.");
                }

                streefcijfer.TakId = streefcijferDto.TakId;
                streefcijfer.Aantal = streefcijferDto.Aantal;

                await dbContext.SaveChangesAsync();
            }
        }

        public async Task DeleteStreefcijfer(int streefcijferId)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                await dbContext.StreefCijfers.Where(s => s.Id == streefcijferId).ExecuteDeleteAsync();
                await dbContext.SaveChangesAsync();
            }
        }

        public async Task<ChauffeurDto> CreateChauffeur(ChauffeurDto chauffeurDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var chauffeur = new Bestuurder
                {
                    Achternaam = chauffeurDto.Achternaam,
                    Voornaam = chauffeurDto.Voornaam
                };

                dbContext.Bestuurders.Add(chauffeur);

                await dbContext.SaveChangesAsync();

                return new ChauffeurDto
                {
                    Id = chauffeur.Id,
                    Achternaam = chauffeur.Achternaam,
                    Voornaam = chauffeur.Voornaam
                };
            }
        }

        public async Task UpdateChauffeur(ChauffeurDto chauffeurDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var chauffeur = await dbContext
                        .Bestuurders
                        .SingleOrDefaultAsync(s => s.Id == chauffeurDto.Id);

                if (chauffeur == null)
                {
                    throw new ArgumentException($"Chauffeur with ID {chauffeurDto.Id} not found.");
                }

                chauffeur.Achternaam = chauffeurDto.Achternaam;
                chauffeur.Voornaam = chauffeurDto.Voornaam;

                await dbContext.SaveChangesAsync();
            }
        }

        public async Task DeleteChauffeur(int chauffeurId)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                await dbContext.Bestuurders.Where(s => s.Id == chauffeurId).ExecuteDeleteAsync();
                await dbContext.SaveChangesAsync();
            }
        }

        public async Task<GebruikerCreatedDto> CreateGebruiker(NewGebruikerDto gebruiker)
        {
            return await _usersService.CreateUser(gebruiker);
        }

        public async Task UpdateGebruiker(GebruikerDto gebruiker)
        {
            await _usersService.UpdateGebruiker(gebruiker);
        }

        public async Task DeleteGebruiker(string email)
        {
            await _usersService.DeleteGebruiker(email);
        }

        public async Task<string> GetPasswordResetCode(string email)
        {
            return await _usersService.GetPasswordResetCode(email);
        }

        public async Task DeleteBestelling(int bestellingId)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var bestelling = await dbContext.Bestellingen.SingleOrDefaultAsync(b => b.Id == bestellingId && b.DeletedOn == null);
                if (bestelling == null)
                {
                    return;
                }

                var user = _httpContextAccessor?.HttpContext?.User;
                if (user == null || user.Identity == null)
                {
                    _logger.LogError("No authentication state or user found when deleting bestelling.");
                    return;
                }

                bestelling.DeletedOn = DateTime.UtcNow;
                bestelling.DeletedBy = user.Identity.Name ?? "Unknown";
                await dbContext.SaveChangesAsync();
            }
        }

        public async Task<IList<ZoneDto>> GetZones()
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var zones = await dbContext
                .Zones
                .AsNoTracking()
                .OrderBy(x => x.Naam)
                .ToListAsync();

                var zoneDtos = zones == null
                    ? new List<ZoneDto>()
                    : zones.Select(zone => new ZoneDto
                    {
                        Id = zone.Id,
                        Naam = zone.Naam
                    }).ToList();

                return zoneDtos;
            }
        }

        public async Task<IList<RondeDto>> GetRondesForChauffeur(int chauffeurId, int scoutsjaarBegin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var rondes = await dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Where(sj => sj.Begin == scoutsjaarBegin)
                    .SelectMany(scoutsjaar => scoutsjaar.Rondes)
                    .Include(ronde => ronde.Zone)
                    .ThenInclude(zone => zone.Straten)
                    .Include(ronde => ronde.Bestuurder)
                    .Where(ronde => ronde.BestuurderId == chauffeurId)
                    .ToListAsync();

                var zoneIds = rondes.Select(ronde => ronde.ZoneId).ToList();

                var bestellingen = await dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Where(sj => sj.Begin == scoutsjaarBegin)
                    .SelectMany(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                    .Include(bestelling => bestelling.Straat)
                    .Where(bestelling => zoneIds.Contains(bestelling.Straat.ZoneId))
                    .ToListAsync();

                var rondeDtos = rondes == null
                    ? new List<RondeDto>()
                    : rondes.Select(ronde =>
                    {
                        var aantalPakken = bestellingen
                        .Where(bestelling => bestelling.Straat.ZoneId == ronde.ZoneId)
                        .Sum(bestelling => bestelling.AantalPakken);

                        return new RondeDto
                        {
                            Id = ronde.Id,
                            ChauffeurId = ronde.BestuurderId,
                            ChauffeurNaam = ronde.Bestuurder.Achternaam + " " + ronde.Bestuurder.Voornaam,
                            ZoneId = ronde.ZoneId,
                            ZoneNaam = ronde.Zone.Naam,
                            Gemeente = ronde.Zone.Gemeente,
                            Straten = ronde.Zone.Straten.Count,
                            Kaartnummer = ronde.Zone.KaartNummer ?? "",
                            ScoutsjaarId = ronde.ScoutsjaarId,
                            Pakken = aantalPakken
                        };
                    }).ToList();

                return rondeDtos;
            }
        }

        public async Task<RondeDto> CreateRonde(int chauffeurId, int scoutsjaarBegin, CreateRondeDto createRondeDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var scoutsjaarModel = await dbContext.Scoutsjaren.SingleAsync(sj => sj.Begin == scoutsjaarBegin);
                var existing = await dbContext.Rondes
                    .Include(ronde => ronde.Bestuurder)
                    .SingleOrDefaultAsync(ronde => ronde.ScoutsjaarId == scoutsjaarModel.Id
                        && ronde.ZoneId == createRondeDto.ZoneId);

                if (existing != null)
                {
                    throw new ArgumentException($"Deze zonde is al toegekend aan {existing.Bestuurder.Achternaam} {existing.Bestuurder.Voornaam}");
                }

                var ronde = new Ronde
                {
                    BestuurderId = chauffeurId,
                    ZoneId = createRondeDto.ZoneId,
                    ScoutsjaarId = scoutsjaarModel.Id
                };

                dbContext.Rondes.Add(ronde);
                await dbContext.SaveChangesAsync();

                ronde = await dbContext.Rondes
                    .Include(ronde => ronde.Zone)
                    .ThenInclude(zone => zone.Straten)
                    .Include(ronde => ronde.Bestuurder)
                    .SingleAsync(r => r.Id == ronde.Id);

                var aantalPakken = await dbContext.Scoutsjaren
                    .Where(sj => sj.Id == scoutsjaarModel.Id)
                    .SelectMany(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                    .Include(bestelling => bestelling.Straat)
                    .Where(bestelling => bestelling.Straat.ZoneId == createRondeDto.ZoneId)
                    .SumAsync(x => x.AantalPakken);

                return new RondeDto
                {
                    Id = ronde.Id,
                    ChauffeurId = ronde.BestuurderId,
                    ChauffeurNaam = ronde.Bestuurder.Achternaam + " " + ronde.Bestuurder.Voornaam,
                    ZoneId = ronde.ZoneId,
                    ZoneNaam = ronde.Zone.Naam,
                    Gemeente = ronde.Zone.Gemeente,
                    Straten = ronde.Zone.Straten.Count,
                    ScoutsjaarId = ronde.ScoutsjaarId,
                    Pakken = aantalPakken
                };
            }
        }

        public async Task<IList<RondeDto>> GetRondes(int scoutsjaarBegin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var rondes = await dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Where(sj => sj.Begin == scoutsjaarBegin)
                    .SelectMany(scoutsjaar => scoutsjaar.Rondes)
                    .Include(ronde => ronde.Zone)
                    .ThenInclude(zone => zone.Straten)
                    .Include(ronde => ronde.Bestuurder)
                    .ToListAsync();

                var bestellingen = await dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Where(sj => sj.Begin == scoutsjaarBegin)
                    .SelectMany(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                    .Include(bestelling => bestelling.Straat)
                    .ToListAsync();

                var bestellingenPerZone = bestellingen
                    .GroupBy(b => b.Straat.ZoneId)
                    .ToDictionary(g => g.Key, g => g.ToList());

                var rondeDtos = rondes == null
                    ? new List<RondeDto>()
                    : rondes.Select(ronde =>
                    {
                        var bestellingenForZone = bestellingenPerZone.ContainsKey(ronde.ZoneId) ? bestellingenPerZone[ronde.ZoneId] : new List<Bestelling>();
                        var adressenCount = bestellingenForZone.GroupBy(b => $"{b.StraatId}-{b.Nummer}").Count();
                        var bestellingenCount = bestellingenForZone.Count;
                        var pakkenCount = bestellingenForZone.Sum(b => b.AantalPakken);
                        var geleverdCount = bestellingenForZone.Where(b => b.Geleverd).Count();
                        var nietGeleverdCount = bestellingenForZone.Where(b => !b.Geleverd).Count();

                        return new RondeDto
                        {
                            Id = ronde.Id,
                            ChauffeurId = ronde.BestuurderId,
                            ChauffeurNaam = ronde.Bestuurder.Achternaam + " " + ronde.Bestuurder.Voornaam,
                            ZoneId = ronde.ZoneId,
                            ZoneNaam = ronde.Zone.Naam,
                            Gemeente = ronde.Zone.Gemeente,
                            Straten = ronde.Zone.Straten.Count,
                            Kaartnummer = ronde.Zone.KaartNummer ?? "",
                            ScoutsjaarId = ronde.ScoutsjaarId,
                            Adressen = adressenCount,
                            Bestellingen = bestellingenCount,
                            Geleverd = geleverdCount,
                            NietGeleverd = nietGeleverdCount,
                            Pakken = pakkenCount
                        };
                    })
                    .OrderBy(x => x.ZoneNaam)
                    .ToList();

                return rondeDtos;
            }
        }

        public async Task<RondeDetailsDto> GetRonde(int scoutsjaarBegin, int rondeId)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                Scoutsjaar? sj = dbContext.Scoutsjaren.AsNoTracking().SingleOrDefault(s => s.Begin == scoutsjaarBegin);
                var ronde = await dbContext.Rondes
                    .AsNoTracking()
                    .Include(x => x.Bestuurder)
                    .Include(x => x.Zone)
                    .SingleOrDefaultAsync(x => x.Id == rondeId && x.ScoutsjaarId == sj.Id);

                if (ronde == null)
                {
                    return new RondeDetailsDto();
                }

                var zone = ronde.Zone;

                var bestellingen = await dbContext.Bestellingen
                    .AsNoTracking()
                    .Include(b => b.Straat)
                    .Where(b => b.DeletedOn == null && b.Straat.ZoneId == ronde.ZoneId && b.ScoutsjaarId == sj.Id)
                    .ToListAsync();

                var rondeDetailsDto = new RondeDetailsDto
                {
                    Id = ronde.Id,
                    ChauffeurId = ronde.BestuurderId,
                    ChauffeurNaam = ronde.Bestuurder != null ? $"{ronde.Bestuurder.Voornaam} {ronde.Bestuurder.Achternaam}" : "",
                    ZoneId = zone != null ? zone.Id : 0,
                    ZoneNaam = zone != null ? zone.Naam : "",
                    PostNummer = zone?.PostNummer ?? 0,
                    Gemeente = zone != null ? zone.Gemeente : "",
                    ScoutsjaarId = sj.Id,
                    Bestellingen = bestellingen.Select(b => new RondeDetailsBestellingDto
                    {
                        BestellingId = b.Id,
                        Naam = b.Naam,
                        Straat = b.Straat.Naam,
                        Nummer = b.Nummer,
                        Bus = b.Bus,
                        AantalPakken = b.AantalPakken,
                        Geleverd = b.Geleverd
                    }).ToList()
                };

                return rondeDetailsDto;
            }
        }

        public async Task UpdateGeleverd(int bestellingId, bool gelevered)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var bestelling = await dbContext.Bestellingen.SingleOrDefaultAsync(b => b.Id == bestellingId && b.DeletedOn == null);
                if (bestelling == null)
                {
                    return;
                }

                bestelling.Geleverd = gelevered;
                await dbContext.SaveChangesAsync();
            }
        }

        public async Task UpdateBetaald(int bestellingId, bool betaald)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var bestelling = await dbContext.Bestellingen.SingleOrDefaultAsync(b => b.Id == bestellingId && b.DeletedOn == null);
                if (bestelling == null)
                {
                    return;
                }

                bestelling.Betaald = betaald;
                await dbContext.SaveChangesAsync();
            }
        }

        public async Task<ChauffeurRondeDetailsDto> GetChauffeurRondeDetails(int scoutsjaarBegin, int chauffeurId)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var zoneIds = await dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Where(sj => sj.Begin == scoutsjaarBegin)
                    .SelectMany(scoutsjaar => scoutsjaar.Rondes)
                    .Where(ronde => ronde.BestuurderId == chauffeurId)
                    .Select(x => x.ZoneId)
                    .ToListAsync();

                var bestellingen = await dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Where(sj => sj.Begin == scoutsjaarBegin)
                    .SelectMany(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                    .Include(bestelling => bestelling.Straat)
                    .ThenInclude(straat => straat.Zone)
                    .Where(b => zoneIds.Contains(b.Straat.ZoneId))
                    .ToListAsync();

                var bestuurder = dbContext.Bestuurders.AsNoTracking().Single(b => b.Id == chauffeurId);

                return new ChauffeurRondeDetailsDto
                {
                    ChauffeurNaam = $"{bestuurder.Voornaam} {bestuurder.Achternaam}",
                    Details = bestellingen.Select(b => new ChauffeurRondeDetailDto
                    {
                        BestellingId = b.Id,
                        ZoneNaam = b.Straat?.Zone?.Naam ?? "",
                        Naam = b.Naam,
                        Straat = b.Straat?.Naam ?? "",
                        Nummer = b.Nummer,
                        Bus = b.Bus,
                        PostNummer = b.Straat?.Zone?.PostNummer.ToString() ?? "",
                        Gemeente = b.Straat?.Zone?.Gemeente ?? "",
                        AantalPakken = b.AantalPakken,
                        Position = b.Latitude.HasValue && b.Longitude.HasValue
                            ? new PositionDto
                            {
                                Latitude = b.Latitude.Value,
                                Longitude = b.Longitude.Value
                            }
                            : null
                    }).ToList()
                };
            }
        }

        public async Task<ChauffeurRondeDetailsDto> GetChauffeurRondeDetailsRoute(int scoutsjaarBegin, int chauffeurId)
        {
            var result = await GetChauffeurRondeDetails(scoutsjaarBegin, chauffeurId);
            await EnsurePositionsAsync(result.Details);

            var routableDetails = result.Details
                .Where(detail => detail.Position != null)
                .ToList();

            if (routableDetails.Count < 2)
            {
                result.RouteWaypoints = routableDetails
                    .Select(detail => detail.Position!)
                    .ToList();
                result.OptimizedDetails = routableDetails;
                result.NonOptimizedDetails = new List<ChauffeurRondeDetailDto>();
                return result;
            }

            if (!_routeXLService.HasCredentials)
            {
                result.RouteMessage = "RouteXL is nog niet geconfigureerd. Voeg een gebruikersnaam en wachtwoord toe in de RouteXL-instellingen om een geoptimaliseerde route op te halen.";
                result.OptimizedDetails = new List<ChauffeurRondeDetailDto>();
                result.NonOptimizedDetails = routableDetails;
                return result;
            }

            var maxStops = await GetRouteXlMaxStopsSetting();
            var routableDetailsToOptimize = maxStops > 0 ? routableDetails.Take(maxStops).ToList() : routableDetails;
            var optimizedStopIds = await _routeXLService.GetOptimizedStopIds(routableDetailsToOptimize);

            if (optimizedStopIds.Count == 0)
            {
                result.RouteMessage = "RouteXL gaf geen geoptimaliseerde route terug voor deze chauffeur.";
                result.OptimizedDetails = new List<ChauffeurRondeDetailDto>();
                result.NonOptimizedDetails = routableDetails;
                return result;
            }

            var optimizedIdSet = new HashSet<int>(optimizedStopIds);

            result.Details = RouteXLRoutePlanner.OrderDetails(result.Details, optimizedStopIds);
            result.RouteWaypoints = RouteXLRoutePlanner.BuildRouteWaypoints(result.Details, optimizedStopIds);

            // Split details into optimized and non-optimized collections
            var nonOptimizedDetails = routableDetails
                .Where(detail => !optimizedIdSet.Contains(detail.BestellingId))
                .ToList();

            // Append waypoints for non-optimized details
            var nonOptimizedWaypoints = nonOptimizedDetails
                .Select(detail => detail.Position!)
                .ToList();
            ((List<PositionDto>)result.RouteWaypoints).AddRange(nonOptimizedWaypoints);

            // Populate separate collections
            result.OptimizedDetails = result.Details
                .Where(d => optimizedIdSet.Contains(d.BestellingId))
                .ToList();
            result.NonOptimizedDetails = nonOptimizedDetails;

            return result;
        }

        private async Task EnsurePositionsAsync(IList<ChauffeurRondeDetailDto> details)
        {
            foreach (var detail in details)
            {
                if (detail.Position != null)
                {
                    continue;
                }

                var response = await _hereGeoCodingService.GetGeocode(detail.Straat, detail.Nummer, detail.PostNummer, detail.Gemeente);

                var firstItem = response.Items.FirstOrDefault();
                if (firstItem == null)
                {
                    continue;
                }

                detail.Position = new PositionDto
                {
                    Latitude = firstItem.Position.Lat,
                    Longitude = firstItem.Position.Lng
                };

                using (var dbContext = _dbContextFactory.CreateDbContext())
                {
                    var bestelling = await dbContext.Bestellingen.SingleOrDefaultAsync(b => b.Id == detail.BestellingId && b.DeletedOn == null);
                    if (bestelling != null)
                    {
                        bestelling.Latitude = firstItem.Position.Lat;
                        bestelling.Longitude = firstItem.Position.Lng;
                        await dbContext.SaveChangesAsync();
                    }
                }
            }
        }

        public async Task<VerkoopPerTakDto> GetVerkoopPerTakRapport(int scoutsjaarBegin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                Scoutsjaar? sj = dbContext
                .Scoutsjaren
                .AsNoTracking()
                .Include(x => x.StreefCijfers)
                .ThenInclude(x => x.Tak)
                .SingleOrDefault(s => s.Begin == scoutsjaarBegin);

                if (sj == null)
                {
                    return new VerkoopPerTakDto();
                }

                var bestellingen = dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Include(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                    .ThenInclude(bestelling => bestelling.Tak)
                    .SingleOrDefault(scoutsjaar => scoutsjaar.Id == sj.Id)
                    ?.Bestellingen
                    ?.Where(b => b.DeletedOn == null)
                    ?.ToList();

                if (bestellingen == null || bestellingen.Count == 0)
                {
                    return new VerkoopPerTakDto();
                }

                var verkoopPerTak = bestellingen
                    .GroupBy(x => x.TakId)
                    .ToDictionary(x => x.Key, x => x.Sum(y => y.AantalPakken));

                var streefcijfersPerTak = sj.StreefCijfers.ToDictionary(x => x.Tak.Id, x => x.Aantal);
                var takken = dbContext.Takken.AsNoTracking().Include(x => x.Leden).ToList();

                var result = new VerkoopPerTakDto
                {
                    ScoutsjaarBegin = scoutsjaarBegin,
                    TakVerkopen = takken.Select(x =>
                    {
                        return new TakVerkoopDto
                        {
                            Naam = x.Naam,
                            AantalPakkenVerkocht = verkoopPerTak.ContainsKey(x.Id) ? verkoopPerTak[x.Id] : 0,
                            Streefcijfer = streefcijfersPerTak.ContainsKey(x.Id) ? streefcijfersPerTak[x.Id] : 0,
                            Leden = x.Leden.Count()
                        };
                    }).ToList()
                };

                return result;
            }
        }

        public async Task<VerkoopPerLidDto> GetVerkoopPerLidRapport(int scoutsjaarBegin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                Scoutsjaar? sj = dbContext
                    .Scoutsjaren
                    .AsNoTracking()
                    .Include(x => x.StreefCijfers)
                    .ThenInclude(x => x.Tak)
                    .SingleOrDefault(s => s.Begin == scoutsjaarBegin);

                if (sj == null)
                {
                    return new VerkoopPerLidDto
                    {
                        LidVerkopen = new List<LidVerkoopDto>()
                    };
                }

                var bestellingen = dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Include(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                    .ThenInclude(bestelling => bestelling.Lid)
                    .ThenInclude(lid => lid.Tak)
                    .SingleOrDefault(scoutsjaar => scoutsjaar.Id == sj.Id)
                    ?.Bestellingen
                    ?.Where(b => b.DeletedOn == null)
                    ?.ToList();

                var leden = await dbContext.Leden.ToDictionaryAsync(x => x.Id, x => x);

                var verkoopPerLid = bestellingen
                    .GroupBy(x => x.LidId)
                    .ToDictionary(x => leden[x.Key], x => x.Sum(y => y.AantalPakken));

                var result = new VerkoopPerLidDto
                {
                    ScoutsjaarBegin = scoutsjaarBegin,
                    LidVerkopen = verkoopPerLid.Select(x =>
                    {
                        return new LidVerkoopDto
                        {
                            Voornaam = x.Key.Voornaam,
                            Achternaam = x.Key.Achternaam,
                            TakNaam = x.Key.Tak != null ? x.Key.Tak.Naam : "Onbekend",
                            AantalPakkenVerkocht = x.Value
                        };
                    }).OrderByDescending(x => x.AantalPakkenVerkocht).ToList()
                };

                return result;
            }
        }

        public async Task<IngaveTotalenDto> GetIngaveTotalen(int scoutsjaarBegin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                Scoutsjaar? sj = await dbContext
                .Scoutsjaren
                .AsNoTracking()
                .Include(x => x.StreefCijfers)
                .ThenInclude(x => x.Tak)
                .SingleOrDefaultAsync(s => s.Begin == scoutsjaarBegin);

                var bestellingen = (await dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Include(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                    .ThenInclude(bestelling => bestelling.Tak)
                    .SingleOrDefaultAsync(scoutsjaar => scoutsjaar.Id == sj.Id))
                    ?.Bestellingen
                    ?.Where(b => b.DeletedOn == null)
                    ?.ToList();

                if (bestellingen == null)
                {
                    return new IngaveTotalenDto();
                }

                var bestellingenByDate = bestellingen
                    .GroupBy(x => x.IngaveDatum.ToLocalTime().Date)
                    .OrderBy(x => x.Key);

                var oplopendTotaal = 0;

                var result = new IngaveTotalenDto
                {
                    Takken = await dbContext.Takken.AsNoTracking().OrderBy(x => x.Afkorting).ToDictionaryAsync(x => x.Afkorting, x => x.Naam),
                    IngaveTotalen = new List<IngaveTotalenRowDto>()
                };

                foreach (var bestellingenOnDate in bestellingenByDate)
                {
                    var ingaveTotalenRowViewModel = new IngaveTotalenRowDto
                    {
                        IngaveDatum = bestellingenOnDate.Key,
                        AantalPerTak = new Dictionary<string, int>()
                    };

                    foreach (var bestelling in bestellingenOnDate)
                    {
                        oplopendTotaal += bestelling.AantalPakken;
                        if (ingaveTotalenRowViewModel.AantalPerTak.ContainsKey(bestelling.Tak.Afkorting))
                        {
                            ingaveTotalenRowViewModel.AantalPerTak[bestelling.Tak.Afkorting] += bestelling.AantalPakken;
                        }
                        else
                        {
                            ingaveTotalenRowViewModel.AantalPerTak.Add(bestelling.Tak.Afkorting, bestelling.AantalPakken);
                        }
                    }

                    ingaveTotalenRowViewModel.OplopendTotaal = oplopendTotaal;

                    result.IngaveTotalen.Add(ingaveTotalenRowViewModel);
                }

                return result;
            }
        }

        public async Task<IDictionary<string, double>> GetVerkoopVerdelingPerPostcode(int scoutsjaarBegin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                Scoutsjaar? sj = await dbContext
                .Scoutsjaren
                .AsNoTracking()
                .Include(x => x.StreefCijfers)
                .ThenInclude(x => x.Tak)
                .SingleOrDefaultAsync(s => s.Begin == scoutsjaarBegin);

                var bestellingen = (await dbContext.Scoutsjaren
                    .AsNoTracking()
                    .Include(scoutsjaar => scoutsjaar.Bestellingen.Where(b => b.DeletedOn == null))
                    .ThenInclude(bestelling => bestelling.Straat)
                    .SingleOrDefaultAsync(scoutsjaar => scoutsjaar.Id == sj.Id))
                    ?.Bestellingen
                    ?.Where(b => b.DeletedOn == null)
                    ?.ToList();

                if (bestellingen == null)
                {
                    return new Dictionary<string, double>();
                }

                var bestellingenByPostcode = bestellingen
                    .GroupBy(x => x.Straat.PostNummer.ToString())
                    .OrderBy(x => x.Key)
                    .ToDictionary(x => x.Key, x => x.Sum(b => (double)b.AantalPakken));

                return bestellingenByPostcode;
            }
        }

        public async Task<int> ImportOnlineBestellingen(int scoutsjaarBegin)
        {
            return await _onlineOrderImporter.GetPendingOnlineBestellingen(scoutsjaarBegin);
        }

        public async Task<IList<PendingOnlineBestellingDto>> GetHangendeBestellingen(int scoutsjaarBegin)
        {
            return await _onlineOrderImporter.GetHangendeBestellingen(scoutsjaarBegin);
        }

        public async Task SaveHangendeBestelling(int hangendeBestellingId, int straatId, int lidId, int scoutsjaarBegin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                using (var transaction = await dbContext.Database.BeginTransactionAsync())
                {
                    try
                    {
                        // Get the hangende bestelling
                        var hangendeBestelling = await dbContext.HangendeBestellingen
                            .SingleOrDefaultAsync(h => h.Id == hangendeBestellingId);

                        if (hangendeBestelling == null)
                        {
                            _logger.LogWarning("HangendeBestelling with ID {Id} not found", hangendeBestellingId);
                            throw new InvalidOperationException("HangendeBestelling not found");
                        }

                        // Get the lid to get the TakId
                        var lid = await dbContext.Leden.Include(l => l.Tak).SingleOrDefaultAsync(l => l.Id == lidId);
                        if (lid == null)
                        {
                            _logger.LogWarning("Lid with ID {Id} not found", lidId);
                            throw new InvalidOperationException("Lid not found");
                        }

                        int takId = lid.TakId;

                        // Get the next BestellingNummer for this scoutsjaar
                        var lastBestelling = await dbContext.Bestellingen
                            .Where(b => b.ScoutsjaarId == hangendeBestelling.ScoutsjaarId && b.DeletedOn == null)
                            .OrderByDescending(b => b.BestellingNummer)
                            .FirstOrDefaultAsync();
                        var nextBestellingNummer = lastBestelling != null ? lastBestelling.BestellingNummer + 1 : 1;

                        // Create and save the new bestelling
                        var bestelling = new Bestelling(hangendeBestelling.Naam, hangendeBestelling.AantalPakken)
                        {
                            BestellingNummer = nextBestellingNummer,
                            OnlineBestellingId = hangendeBestelling.OnlineBestellingId,
                            Telefoon = hangendeBestelling.Telefoon ?? "",
                            Opmerkingen = hangendeBestelling.Opmerkingen ?? "",
                            Betaald = hangendeBestelling.Betaald,
                            Geleverd = hangendeBestelling.Geleverd,
                            LidId = lidId,
                            StraatId = straatId,
                            TakId = takId,
                            Nummer = hangendeBestelling.Nummer ?? "",
                            Bus = hangendeBestelling.Bus ?? "",
                            IngaveDatum = hangendeBestelling.DatumAangemaakt ?? DateTime.UtcNow,
                            ScoutsjaarId = hangendeBestelling.ScoutsjaarId
                        };

                        dbContext.Bestellingen.Add(bestelling);

                        // Mark the hangende bestelling as processed (or delete it)
                        // We'll delete it since the user wants it to disappear
                        dbContext.HangendeBestellingen.Remove(hangendeBestelling);

                        await dbContext.SaveChangesAsync();
                        await transaction.CommitAsync();

                        _logger.LogInformation("Saved hangende bestelling: HangendeBestellingId={HangendeBestellingId}, Naam={Naam}, StraatId={StraatId}, LidId={LidId}",
                            hangendeBestellingId, hangendeBestelling.Naam, straatId, lidId);
                    }
                    catch (Exception ex)
                    {
                        await transaction.RollbackAsync();
                        _logger.LogError(ex, "Failed to save hangende bestelling: HangendeBestellingId={HangendeBestellingId}", hangendeBestellingId);
                        throw;
                    }
                }
            }
        }

        public async Task<IList<InstellingDto>> GetInstellingen()
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var instellingen = await dbContext
                .Instellingen
                .AsNoTracking()
                .OrderBy(x => x.Key)
                .ToListAsync();

                var instellingDtos = instellingen == null
                    ? new List<InstellingDto>()
                    : instellingen.Select(instelling => new InstellingDto
                    {
                        Id = instelling.Id,
                        Key = instelling.Key,
                        Value = instelling.Value
                    }).ToList();

                return instellingDtos;
            }
        }

        public async Task UpdateInstelling(InstellingDto instellingDto)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var instelling = await dbContext
                        .Instellingen
                        .FirstOrDefaultAsync(s => s.Id == instellingDto.Id);

                if (instelling == null)
                {
                    instelling = new Instelling(instellingDto.Key, instellingDto.Value);
                    dbContext.Instellingen.Add(instelling);
                }
                else
                {
                    instelling.Key = instellingDto.Key;
                    instelling.Value = instellingDto.Value;
                }

                await dbContext.SaveChangesAsync();
            }
        }

        public async Task<IList<string>> ImportLeden(Stream fileStream, string fileName)
        {
            var results = new List<string>();
            var lineCounter = 1;
            var importedCount = 0;

            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var leden = await dbContext.Leden.ToListAsync();
                var takken = await dbContext.Takken.ToListAsync();

                using (var streamReader = new StreamReader(fileStream))
                {
                    string? line;
                    while ((line = await streamReader.ReadLineAsync()) is not null)
                    {
                        try
                        {
                            if (lineCounter == 1)
                            {
                                continue;
                            }

                            var parts = line.Split(line.Contains(";") ? ';' : ',');
                            var voornaam = ToTitleCase(parts[0]);
                            var achternaam = ToTitleCase(parts[1]);
                            var functies = parts[2];

                            var functiesParts = functies.Split('_');
                            var takNaam = ToTitleCase(functiesParts[1]);
                            var takAfkorting = Tak.GetAfkorting(takNaam);
                            var functie = "";
                            if (functiesParts.Length > 2)
                            {
                                functie = ToTitleCase(functiesParts[2]);
                            }

                            var tak = takken.SingleOrDefault(t => t.Afkorting == takAfkorting);
                            if (tak == null)
                            {
                                results.Add($"Fout op lijn {lineCounter}: Onbekende tak ({takNaam}).");
                                continue;
                            }

                            var lid = leden.SingleOrDefault(l => l.Voornaam == voornaam && l.Achternaam == achternaam);
                            if (lid == null)
                            {
                                lid = new Lid(voornaam, achternaam);
                                dbContext.Leden.Add(lid);
                            }

                            lid.Functie = functie;
                            lid.TakId = tak.Id;

                            importedCount++;
                        }
                        catch (Exception e)
                        {
                            results.Add($"Fout op lijn {lineCounter}: {e.Message}");
                        }
                        finally
                        {
                            lineCounter++;
                        }
                    }
                }

                await dbContext.SaveChangesAsync();
            }

            results.Insert(0, $"Er werden {importedCount} leden geïmporteerd.");

            return results;
        }

        private static string ToTitleCase(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            var textInfo = CultureInfo.CurrentCulture.TextInfo;
            return textInfo.ToTitleCase(input.ToLower());
        }

        private async Task<int> GetRouteXlMaxStopsSetting()
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var instelling = await dbContext.Instellingen
                    .AsNoTracking()
                    .FirstOrDefaultAsync(i => i.Key == InstellingenKeys.RouteXL_MaxStops);

                if (instelling != null && int.TryParse(instelling.Value, out int maxStops))
                {
                    return maxStops;
                }

                // Default to 10 if not set, matching the previous hard-coded value
                return 10;
            }
        }
    }
}
