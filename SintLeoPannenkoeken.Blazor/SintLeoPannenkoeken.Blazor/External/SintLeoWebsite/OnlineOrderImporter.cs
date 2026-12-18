using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;
using SintLeoPannenkoeken.Blazor.Client.Pages;
using SintLeoPannenkoeken.Blazor.Data;
using SintLeoPannenkoeken.Blazor.Models;

namespace SintLeoPannenkoeken.Blazor.External.SintLeoWebsite
{
    public class OnlineOrderImporter
    {
        private readonly IDbContextFactory<ApplicationDbContext> _dbContextFactory;
        private readonly SintLeoWebsiteService _sintLeoWebsiteService;
        private readonly ILogger<OnlineOrderImporter> _logger;

        // Semaphore locks to prevent concurrent imports for the same scoutsjaar
        // This prevents race conditions within the same application instance
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> _importLocks = new();

        public OnlineOrderImporter(
            IDbContextFactory<ApplicationDbContext> dbContextFactory,
            SintLeoWebsiteService sintLeoWebsiteService,
            ILogger<OnlineOrderImporter> logger)
        {
            _dbContextFactory = dbContextFactory;
            _sintLeoWebsiteService = sintLeoWebsiteService;
            _logger = logger;
        }

        /// <summary>
        /// Determines if a DbUpdateException is caused by a duplicate key violation
        /// for the unique constraints on OnlineBestellingId and ScoutsjaarId
        /// </summary>
        private bool IsDuplicateOnlineBestellingException(DbUpdateException ex)
        {
            // Check both possible unique index names
            var message = ex.InnerException?.Message ?? ex.Message;
            return message.Contains("IX_Bestellingen_OnlineBestellingId_ScoutsjaarId")
                || message.Contains("IX_HangendeBestellingen_OnlineBestellingId_ScoutsjaarId");
        }

        public async Task<int> GetPendingOnlineBestellingen(int scoutsjaarBegin)
        {
            // Acquire semaphore lock for this scoutsjaar to prevent concurrent imports
            var semaphore = _importLocks.GetOrAdd(scoutsjaarBegin, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync();
            try
            {
                _logger.LogDebug("Starting import for scoutsjaar {ScoutsjaarBegin}", scoutsjaarBegin);
                
                var onlineBestellingen = await _sintLeoWebsiteService.GetOnlineBestelingen(scoutsjaarBegin);
                
                using (var dbContext = _dbContextFactory.CreateDbContext())
                {
                    var scoutsjaar = await dbContext.Scoutsjaren.SingleOrDefaultAsync(sj => sj.Begin == scoutsjaarBegin);
                    if (scoutsjaar == null)
                    {
                        _logger.LogWarning("Scoutsjaar {ScoutsjaarBegin} not found", scoutsjaarBegin);
                        return 0;
                    }

                    // Get the current maximum BestellingNummer for this scoutsjaar
                    // to assign sequential numbers to imported orders
                    var lastBestelling = await dbContext.Bestellingen
                        .Where(b => b.ScoutsjaarId == scoutsjaar.Id)
                        .OrderByDescending(b => b.BestellingNummer)
                        .FirstOrDefaultAsync();
                    var nextBestellingNummer = lastBestelling != null ? lastBestelling.BestellingNummer + 1 : 1;

                    // Load reference data once
                    var straten = await dbContext.Straten.ToListAsync();
                    var leden = await dbContext.Leden.Include(l => l.Tak).ToListAsync();
                    
                    // Load default lid for online bestellings with empty Lid field
                    var defaultLidInstelling = await dbContext.Instellingen
                        .FirstOrDefaultAsync(i => i.Key == InstellingenKeys.OnlineBestelling_GeenLid);
                    Lid? defaultLid = null;
                    if (defaultLidInstelling != null && int.TryParse(defaultLidInstelling.Value, out var lidId))
                    {
                        defaultLid = leden.FirstOrDefault(l => l.Id == lidId);
                        if (defaultLid != null)
                        {
                            _logger.LogDebug("Loaded default lid ID {DefaultLidId} for online bestellings with empty Lid", defaultLid.Id);
                        }
                    }

                    // Load basis street for "Afhalen" (pickup) orders
                    var basisStraatInstelling = await dbContext.Instellingen
                        .FirstOrDefaultAsync(i => i.Key == InstellingenKeys.AanduidingBasisInStraten);
                    Straat? basisStraat = null;
                    if (basisStraatInstelling != null && int.TryParse(basisStraatInstelling.Value, out var basisStraatId))
                    {
                        basisStraat = straten.FirstOrDefault(s => s.Id == basisStraatId);
                        if (basisStraat != null)
                        {
                            _logger.LogDebug("Loaded basis street ID {BasisStraatId} for Afhalen orders", basisStraat.Id);
                        }
                    }

                    var hangendeBestellingen = new List<HangendeBestelling>();
                    int successfullyImportedCount = 0;

                    foreach (var onlineBestelling in onlineBestellingen)
                    {
                        // Skip orders with failed, expired, or cancelled payments
                        if (onlineBestelling.PaymentStatus == "Cancelled" || 
                            onlineBestelling.PaymentStatus == "Failed" || 
                            onlineBestelling.PaymentStatus == "Expired")
                        {
                            _logger.LogDebug("Skipping online bestelling with {PaymentStatus} payment status: Id={Id}, Naam={Naam}", 
                                onlineBestelling.PaymentStatus, onlineBestelling.Id, onlineBestelling.Naam);
                            continue; // Skip failed/expired/cancelled orders
                        }

                        if (await IsAlreadyImported(dbContext, onlineBestelling.Id, scoutsjaar.Id))
                        {
                            continue; // Already imported
                        }

                        // Check if Lid is empty/whitespace - if so, use the default lid as a match
                        Lid? lidMatch = null;
                        Straat? straatMatch = null;
                        
                        var lidNaam = onlineBestelling.Lid?.Trim();
                        
                        // Check if this is a pickup order (Afhalen) - force basis street if configured
                        bool isAfhalen = onlineBestelling.Levering?.Trim().Equals("Afhalen", StringComparison.OrdinalIgnoreCase) == true;
                        
                        if (isAfhalen && basisStraat != null)
                        {
                            // For pickup orders, use the basis street
                            straatMatch = basisStraat;
                            _logger.LogDebug("Online bestelling {Id} is Afhalen, using basis street ID {BasisStraatId}", 
                                onlineBestelling.Id, basisStraat.Id);
                            
                            // Still try to match the lid
                            if (string.IsNullOrEmpty(lidNaam))
                            {
                                lidMatch = defaultLid;
                            }
                            else
                            {
                                // Match lid without street (we already forced the street)
                                lidMatch = MatchLid(onlineBestelling, leden);
                            }
                        }
                        else if (string.IsNullOrEmpty(lidNaam))
                        {
                            // Empty Lid - use default lid if configured
                            lidMatch = defaultLid;
                            if (defaultLid != null)
                            {
                                _logger.LogDebug("Online bestelling {Id} has empty Lid, using default lid {DefaultLidId}", 
                                    onlineBestelling.Id, defaultLid.Id);
                            }
                            
                            // Still try to match the street
                            var straatNaam = onlineBestelling.Straat?.ToLower().Trim() ?? "";
                            var postcode = onlineBestelling.Postcode?.Trim() ?? "";
                            straatMatch = straten.FirstOrDefault(s => 
                                (s.Naam?.ToLower().Trim() ?? "") == straatNaam && s.PostNummer.ToString() == postcode);
                        }
                        else
                        {
                            // Non-empty Lid - use the normal matching logic
                            (straatMatch, lidMatch) = MatchOrder(onlineBestelling, straten, leden);
                        }

                        if (straatMatch != null && lidMatch != null)
                        {
                            // Full match - save to Bestellingen table with sequential BestellingNummer
                            await SaveMatchedBestelling(dbContext, onlineBestelling, scoutsjaar.Id, straatMatch.Id, lidMatch.Id, nextBestellingNummer);
                            successfullyImportedCount++;
                            nextBestellingNummer++; // Increment for the next order
                        }
                        else
                        {
                            // Partial or no match - store in HangendeBestellingen
                            var proposedLidId = lidMatch?.Id;
                            var hangendeBestelling = CreateHangendeBestelling(
                                onlineBestelling, scoutsjaar.Id, straatMatch?.Id, proposedLidId);
                            hangendeBestellingen.Add(hangendeBestelling);
                        }
                    }

                    await SaveHangendeBestellingen(dbContext, hangendeBestellingen, scoutsjaar.Id);

                    _logger.LogDebug("Import completed for scoutsjaar {ScoutsjaarBegin}, imported {Count} orders", scoutsjaarBegin, successfullyImportedCount);
                    return successfullyImportedCount;
                }
            }
            finally
            {
                semaphore.Release();
                _logger.LogDebug("Released import lock for scoutsjaar {ScoutsjaarBegin}", scoutsjaarBegin);
            }
        }

        private async Task SaveMatchedBestelling(ApplicationDbContext dbContext, PendingOnlineBestellingDto onlineBestelling, int scoutsjaarId, int straatId, int lidId, int bestellingNummer)
        {
            var takId = await GetTakIdForLid(dbContext, lidId);
            
            // Handle overschrijving (bank transfer) - mark as not paid initially
            // since we need to manually verify the bank transfer
            var betaald = onlineBestelling.PaymentMethod?.Equals("overschrijving", StringComparison.OrdinalIgnoreCase) == true
                ? false
                : onlineBestelling.Betaald;
            
            var bestelling = new Bestelling(onlineBestelling.Naam, onlineBestelling.AantalPakken)
            {
                BestellingNummer = bestellingNummer,
                OnlineBestellingId = onlineBestelling.Id,
                Telefoon = onlineBestelling.Telefoon ?? "",
                Opmerkingen = onlineBestelling.Opmerkingen ?? "",
                Betaald = betaald,
                Geleverd = onlineBestelling.Geleverd,
                LidId = lidId,
                StraatId = straatId,
                TakId = takId,
                Nummer = onlineBestelling.Nummer ?? "",
                Bus = onlineBestelling.Bus ?? "",
                IngaveDatum = onlineBestelling.DatumAangemaakt ?? DateTime.UtcNow,
                ScoutsjaarId = scoutsjaarId
            };

            dbContext.Bestellingen.Add(bestelling);
            
            try
            {
                await dbContext.SaveChangesAsync();
                _logger.LogInformation("Saved matched bestelling: OnlineBestellingId={OnlineBestellingId}, Naam={Naam}, Straat={Straat}, AantalPakken={AantalPakken}",
                    onlineBestelling.Id, onlineBestelling.Naam, onlineBestelling.Straat, onlineBestelling.AantalPakken);
            }
            catch (DbUpdateException ex) when (IsDuplicateOnlineBestellingException(ex))
            {
                // Duplicate detected - another process already imported this order
                // This can happen if the unique constraint catches a race condition
                // between the IsAlreadyImported check and the save
                _logger.LogDebug("Duplicate OnlineBestellingId detected, skipping: OnlineBestellingId={OnlineBestellingId}, Naam={Naam}", 
                    onlineBestelling.Id, onlineBestelling.Naam);
                // Rollback the add since save failed
                dbContext.Entry(bestelling).State = EntityState.Detached;
                // Clear the tracker
                dbContext.ChangeTracker.Clear();
            }
        }
        
        private async Task<int> GetTakIdForLid(ApplicationDbContext dbContext, int lidId)
        {
            var lid = await dbContext.Leden.Include(l => l.Tak).FirstOrDefaultAsync(l => l.Id == lidId);
            return lid?.TakId ?? 0;
        }

        private async Task<bool> IsAlreadyImported(ApplicationDbContext dbContext, int onlineBestellingId, int scoutsjaarId)
        {
            return await dbContext.Bestellingen
                .AnyAsync(b => b.OnlineBestellingId == onlineBestellingId && b.ScoutsjaarId == scoutsjaarId);
        }

        internal (Straat?, Lid?) MatchOrder(PendingOnlineBestellingDto onlineBestelling, List<Straat> straten, List<Lid> leden)
        {
            // Try to match street (lowercase + trimmed + postcode)
            var straatNaam = onlineBestelling.Straat?.ToLower().Trim() ?? "";
            var postcode = onlineBestelling.Postcode?.Trim() ?? "";
            var straatMatch = straten.FirstOrDefault(s => 
                (s.Naam?.ToLower().Trim() ?? "") == straatNaam && s.PostNummer.ToString() == postcode);

            // Try to match member (firstname + lastname or lastname + firstname, lowercase + trimmed + Tak)
            var lidMatch = MatchLid(onlineBestelling, leden);

            return (straatMatch, lidMatch);
        }
        
        private Lid? MatchLid(PendingOnlineBestellingDto onlineBestelling, List<Lid> leden)
        {
            var lidNaamParts = onlineBestelling.Lid?.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) ?? new string[0];
            var takNaam = onlineBestelling.Tak?.ToLower().Trim() ?? "";

            Lid? lidMatch = null;
            if (lidNaamParts.Length >= 2)
            {
                // Try all possible splits for firstname/lastname in both orders
                // For "First Middle Last", try:
                // - First + Middle Last (firstname, lastname)
                // - Middle Last + First (lastname, firstname)
                // - First Middle + Last (firstname, lastname)
                // - Last + First Middle (lastname, firstname)
                
                // Try splitting at position 1: first part as firstname, rest as lastname
                for (int splitIndex = 1; splitIndex < lidNaamParts.Length; splitIndex++)
                {
                    var voornaam = string.Join(" ", lidNaamParts.Take(splitIndex)).ToLower().Trim();
                    var achternaam = string.Join(" ", lidNaamParts.Skip(splitIndex)).ToLower().Trim();
                    
                    lidMatch = leden.FirstOrDefault(l => 
                        (l.Voornaam?.ToLower().Trim() ?? "") == voornaam && 
                        (l.Achternaam?.ToLower().Trim() ?? "") == achternaam &&
                        (l.Tak?.Naam?.ToLower().Trim() ?? "") == takNaam);
                    
                    if (lidMatch != null)
                        break;
                    
                    // Try reversed: first part as lastname, rest as firstname
                    lidMatch = leden.FirstOrDefault(l => 
                        (l.Voornaam?.ToLower().Trim() ?? "") == achternaam && 
                        (l.Achternaam?.ToLower().Trim() ?? "") == voornaam &&
                        (l.Tak?.Naam?.ToLower().Trim() ?? "") == takNaam);
                    
                    if (lidMatch != null)
                        break;
                }
            }
            
            // If no match found and Lid is empty, return null (the caller will use defaultLid)
            return lidMatch;
        }

        private HangendeBestelling CreateHangendeBestelling(
            PendingOnlineBestellingDto onlineBestelling,
            int scoutsjaarId,
            int? proposedStraatId,
            int? proposedLidId)
        {
            return new HangendeBestelling
            {
                OnlineBestellingId = onlineBestelling.Id,
                Naam = onlineBestelling.Naam,
                Telefoon = onlineBestelling.Telefoon,
                Email = onlineBestelling.Email,
                AantalPakken = onlineBestelling.AantalPakken,
                Opmerkingen = onlineBestelling.Opmerkingen,
                Betaald = onlineBestelling.Betaald,
                Geleverd = onlineBestelling.Geleverd,
                PaymentStatus = onlineBestelling.PaymentStatus,
                PaymentMethod = onlineBestelling.PaymentMethod,
                Straat = onlineBestelling.Straat,
                Nummer = onlineBestelling.Nummer,
                Bus = onlineBestelling.Bus,
                Postcode = onlineBestelling.Postcode,
                Gemeente = onlineBestelling.Gemeente,
                LidNaam = onlineBestelling.Lid,
                Tak = onlineBestelling.Tak,
                Levering = onlineBestelling.Levering,
                DatumAangemaakt = onlineBestelling.DatumAangemaakt,
                ScoutsjaarId = scoutsjaarId,
                ProposedStraatId = proposedStraatId,
                ProposedLidId = proposedLidId,
                Verwerkt = false,
                RawData = onlineBestelling.RawData
            };
        }

        private async Task SaveHangendeBestellingen(ApplicationDbContext dbContext, List<HangendeBestelling> hangendeBestellingen, int scoutsjaarId)
        {
            if (hangendeBestellingen.Count == 0)
            {
                return;
            }

            // Check for existing entries to avoid duplicates
            var existingHangendeIds = await dbContext.HangendeBestellingen
                .Where(h => h.ScoutsjaarId == scoutsjaarId)
                .Select(h => h.OnlineBestellingId)
                .ToListAsync();

            var newHangende = hangendeBestellingen
                .Where(h => !existingHangendeIds.Contains(h.OnlineBestellingId))
                .ToList();

            if (newHangende.Count > 0)
            {
                _logger.LogInformation("Saving {Count} new hangende bestellingen", newHangende.Count);
                
                try
                {
                    await dbContext.HangendeBestellingen.AddRangeAsync(newHangende);
                    await dbContext.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (IsDuplicateOnlineBestellingException(ex))
                {
                    // Duplicate detected - another process already added these pending orders
                    // Log each duplicate and continue
                    foreach (var hb in newHangende)
                    {
                        _logger.LogDebug("Duplicate HangendeBestelling detected, skipping: OnlineBestellingId={OnlineBestellingId}, Naam={Naam}", 
                            hb.OnlineBestellingId, hb.Naam);
                    }
                    // Detach all added entities
                    foreach (var hb in newHangende)
                    {
                        dbContext.Entry(hb).State = EntityState.Detached;
                    }
                    dbContext.ChangeTracker.Clear();
                }
            }
        }

        public async Task<IList<PendingOnlineBestellingDto>> GetHangendeBestellingen(int scoutsjaarBegin)
        {
            using (var dbContext = _dbContextFactory.CreateDbContext())
            {
                var scoutsjaar = await dbContext.Scoutsjaren.SingleOrDefaultAsync(sj => sj.Begin == scoutsjaarBegin);
                if (scoutsjaar == null)
                {
                    _logger.LogWarning("Scoutsjaar {ScoutsjaarBegin} not found for hangende bestellingen", scoutsjaarBegin);
                    return new List<PendingOnlineBestellingDto>();
                }

                var hangendeBestellingen = await dbContext.HangendeBestellingen
                    .Where(h => h.ScoutsjaarId == scoutsjaar.Id && !h.Verwerkt)
                    .OrderBy(h => h.DatumAangemaakt)
                    .ToListAsync();

                return hangendeBestellingen.Select(ConvertToPendingOnlineBestellingDto).ToList();
            }
        }

        private PendingOnlineBestellingDto ConvertToPendingOnlineBestellingDto(HangendeBestelling h)
        {
            return new PendingOnlineBestellingDto
            {
                Id = h.Id,
                OnlineBestellingId = h.OnlineBestellingId,
                Naam = h.Naam,
                Telefoon = h.Telefoon,
                Email = h.Email,
                AantalPakken = h.AantalPakken,
                Opmerkingen = h.Opmerkingen,
                Betaald = h.Betaald,
                Geleverd = h.Geleverd,
                PaymentStatus = h.PaymentStatus,
                PaymentMethod = h.PaymentMethod,
                Straat = h.Straat,
                Nummer = h.Nummer,
                Bus = h.Bus,
                Postcode = h.Postcode,
                Gemeente = h.Gemeente,
                Lid = h.LidNaam,
                Tak = h.Tak,
                Levering = h.Levering,
                DatumAangemaakt = h.DatumAangemaakt,
                ProposedLidId = h.ProposedLidId,
                ProposedStraatId = h.ProposedStraatId,
                Verwerkt = h.Verwerkt,
                RawData = h.RawData
            };
        }
    }
}
