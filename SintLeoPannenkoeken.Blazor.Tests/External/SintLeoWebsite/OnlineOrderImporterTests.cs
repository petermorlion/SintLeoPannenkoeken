#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SintLeoPannenkoeken.Blazor.Client.Pages;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;
using SintLeoPannenkoeken.Blazor.Data;
using SintLeoPannenkoeken.Blazor.External.SintLeoWebsite;
using SintLeoPannenkoeken.Blazor.Models;
using System.Net.Http;
using Xunit;

namespace SintLeoPannenkoeken.Blazor.Tests.External.SintLeoWebsite
{
    public class OnlineOrderImporterTests
    {
        [Fact]
        public void MatchOrder_FirstNameLastName_ShouldMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "Sammy Neels",
                Tak = "Zeehondjes"
            };
            
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid.Id, lidMatch.Id);
        }

        [Fact]
        public void MatchOrder_LastNameFirstName_ShouldMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "Neels Sammy",
                Tak = "Zeehondjes"
            };
            
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid.Id, lidMatch.Id);
        }

        [Fact]
        public void MatchOrder_MultipleMiddleNames_FirstNameLastName_ShouldMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "Jan Michael De Smet",
                Tak = "Welpen"
            };
            
            var tak = new Tak("Welpen");
            var lid = new Lid("Jan Michael", "De Smet") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid.Id, lidMatch.Id);
        }

        [Fact]
        public void MatchOrder_MultipleMiddleNames_LastNameFirstName_ShouldMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "De Smet Jan Michael",
                Tak = "Welpen"
            };
            
            var tak = new Tak("Welpen");
            var lid = new Lid("Jan Michael", "De Smet") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid.Id, lidMatch.Id);
        }

        [Fact]
        public void MatchOrder_WrongTak_ShouldNotMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "Sammy Neels",
                Tak = "Welpen"
            };
            
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.Null(lidMatch);
        }

        [Fact]
        public void MatchOrder_CaseInsensitive_ShouldMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "SAMMY NEELS",
                Tak = "zeeHONDJES"
            };
            
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid.Id, lidMatch.Id);
        }

        [Fact]
        public void MatchOrder_WithExtraSpaces_ShouldMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "  Sammy   Neels  ",
                Tak = "Zeehondjes"
            };
            
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid.Id, lidMatch.Id);
        }

        [Fact]
        public void MatchOrder_EmptyLidName_ShouldNotMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "",
                Tak = "Zeehondjes"
            };
            
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.Null(lidMatch);
        }

        [Fact]
        public void MatchOrder_SingleName_ShouldNotMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "Sammy",
                Tak = "Zeehondjes"
            };
            
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.Null(straatMatch);
            Assert.Null(lidMatch);
        }

        [Fact]
        public void MatchOrder_StreetAndLid_ShouldMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Straat = "Kerkstraat",
                Postcode = "8310",
                Lid = "Sammy Neels",
                Tak = "Zeehondjes"
            };
            
            var straat = new Straat("Kerkstraat", "Assebroek") { PostNummer = 8310 };
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var straten = new List<Straat> { straat };
            var leden = new List<Lid> { lid };
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert
            Assert.NotNull(straatMatch);
            Assert.Equal(straat.Id, straatMatch.Id);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid.Id, lidMatch.Id);
        }

        [Fact]
        public void MatchOrder_PrefersFirstNameLastName_WhenBothExist()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            // Two members with reversed names
            var tak = new Tak("Zeehondjes");
            var lid1 = new Lid("Sammy", "Neels") { Tak = tak };
            var lid2 = new Lid("Neels", "Sammy") { Tak = tak };
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "Sammy Neels",
                Tak = "Zeehondjes"
            };
            
            var leden = new List<Lid> { lid1, lid2 };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert - should match the first one (Sammy Neels)
            Assert.Null(straatMatch);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid1.Id, lidMatch.Id);
        }

        [Fact]
        public void MatchOrder_WithDifferentCasesAndSpaces_BothFormats_ShouldMatch()
        {
            // Arrange
            var importer = new OnlineOrderImporter(null, null, null);
            
            var tak = new Tak("  ZEEHONDJES  ");
            var lid = new Lid("  Sammy  ", "  Neels  ") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Test firstname lastname format
            var onlineBestelling1 = new PendingOnlineBestellingDto
            {
                Lid = "  SAMMY   NEELS  ",
                Tak = "  zeehondJES  "
            };
            
            // Test lastname firstname format
            var onlineBestelling2 = new PendingOnlineBestellingDto
            {
                Lid = "  NEELS   SAMMY  ",
                Tak = "  zeehondJES  "
            };
            
            // Act & Assert for firstname lastname
            var (straatMatch1, lidMatch1) = importer.MatchOrder(onlineBestelling1, straten, leden);
            Assert.Null(straatMatch1);
            Assert.NotNull(lidMatch1);
            Assert.Equal(lid.Id, lidMatch1.Id);
            
            // Act & Assert for lastname firstname
            var (straatMatch2, lidMatch2) = importer.MatchOrder(onlineBestelling2, straten, leden);
            Assert.Null(straatMatch2);
            Assert.NotNull(lidMatch2);
            Assert.Equal(lid.Id, lidMatch2.Id);
        }

        [Fact]
        public void MatchOrder_WithCancelledPaymentStatus_ShouldStillMatch()
        {
            // Arrange - This test verifies that MatchOrder itself doesn't filter by PaymentStatus
            // The filtering happens at a higher level in GetPendingOnlineBestellingen
            var importer = new OnlineOrderImporter(null, null, null);
            
            var onlineBestelling = new PendingOnlineBestellingDto
            {
                Lid = "Sammy Neels",
                Tak = "Zeehondjes",
                PaymentStatus = "Cancelled"
            };
            
            var tak = new Tak("Zeehondjes");
            var lid = new Lid("Sammy", "Neels") { Tak = tak };
            var leden = new List<Lid> { lid };
            var straten = new List<Straat>();
            
            // Act
            var (straatMatch, lidMatch) = importer.MatchOrder(onlineBestelling, straten, leden);
            
            // Assert - MatchOrder should still work regardless of PaymentStatus
            // The PaymentStatus filtering is done elsewhere
            Assert.Null(straatMatch);
            Assert.NotNull(lidMatch);
            Assert.Equal(lid.Id, lidMatch.Id);
        }

        [Fact]
        public async Task GetPendingOnlineBestellingen_FiltersCancelledOrders()
        {
            // Arrange: Use in-memory database
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            
            using var dbContext = new ApplicationDbContext(options);
            dbContext.Scoutsjaren.Add(new Scoutsjaar(2024, 10) { Id = 1 });
            await dbContext.SaveChangesAsync();
            
            var dbContextFactory = new InMemoryDbContextFactory(options);
            var service = new MockSintLeoWebsiteService
            {
                Bestellingen = new List<PendingOnlineBestellingDto>
                {
                    new() { Id = 1, PaymentStatus = "Cancelled", Naam = "Cancelled" },
                    new() { Id = 2, PaymentStatus = "Failed", Naam = "Failed" },
                    new() { Id = 3, PaymentStatus = "Expired", Naam = "Expired" },
                    new() { Id = 4, PaymentStatus = "Paid", Naam = "Paid",
                        AantalPakken = 5, Straat = "S", Postcode = "1", Lid = "L", Tak = "T", DatumAangemaakt = DateTime.Now }
                }
            };
            
            var importer = new OnlineOrderImporter(dbContextFactory, service, new TestLogger());
            
            // Act
            await importer.GetPendingOnlineBestellingen(2024);
            
            // Assert: Cancelled, Failed, and Expired orders should NOT be in HangendeBestellingen
            using var checkDb = new ApplicationDbContext(options);
            var hangende = await checkDb.HangendeBestellingen.ToListAsync();
            Assert.Single(hangende);
            Assert.Equal(4, hangende[0].OnlineBestellingId);
        }
        
        [Fact]
        public async Task SaveMatchedBestelling_Overschrijving_MarksAsNotPaid()
        {
            // Arrange: Use in-memory database
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            
            using var dbContext = new ApplicationDbContext(options);
            var tak = new Tak("Zeehondjes") { Id = 1, Afkorting = "ZH" };
            var lid = new Lid("Sammy", "Neels") { Id = 1, Tak = tak };
            var straat = new Straat("Kerkstraat", "Assebroek") { Id = 1, PostNummer = 8310 };
            dbContext.Takken.Add(tak);
            dbContext.Leden.Add(lid);
            dbContext.Straten.Add(straat);
            dbContext.Scoutsjaren.Add(new Scoutsjaar(2024, 10) { Id = 1 });
            await dbContext.SaveChangesAsync();
            
            var dbContextFactory = new InMemoryDbContextFactory(options);
            
            var service = new MockSintLeoWebsiteService
            {
                Bestellingen = new List<PendingOnlineBestellingDto>
                {
                    new()
                    {
                        Id = 1,
                        Naam = "Sammy Neels",
                        AantalPakken = 5,
                        Telefoon = "0123456789",
                        Opmerkingen = "Test",
                        Betaald = true, // This is true from PaymentStatus
                        Geleverd = false,
                        Straat = "Kerkstraat",
                        Postcode = "8310",
                        Nummer = "1",
                        Bus = "",
                        Lid = "Sammy Neels",
                        Tak = "Zeehondjes",
                        Levering = "Afhalen",
                        DatumAangemaakt = DateTime.Now,
                        PaymentStatus = "Paid",
                        PaymentMethod = "overschrijving" // Bank transfer should mark as not paid
                    }
                }
            };
            
            var importer = new OnlineOrderImporter(dbContextFactory, service, new TestLogger());
            
            // Act
            await importer.GetPendingOnlineBestellingen(2024);
            
            // Assert: The bestelling should be created with Betaald = false because of overschrijving
            using var checkDb = new ApplicationDbContext(options);
            var bestelling = await checkDb.Bestellingen.FirstOrDefaultAsync();
            Assert.NotNull(bestelling);
            Assert.Equal(1, bestelling.OnlineBestellingId);
            Assert.False(bestelling.Betaald); // Should be false for overschrijving
        }

        [Fact]
        public async Task GetPendingOnlineBestellingen_Afhalen_UsesBasisStreet()
        {
            // Arrange: Use in-memory database
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            
            using var dbContext = new ApplicationDbContext(options);
            
            // Setup basis street setting
            var basisStraat = new Straat("Basisstraat", "Basisstad") { Id = 100, PostNummer = 1000 };
            var straatForDelivery = new Straat("Deliverystraat", "Deliverystad") { Id = 101, PostNummer = 2000 };
            
            // Setup lid and tak
            var tak = new Tak("Zeehondjes") { Id = 1, Afkorting = "ZH" };
            var lid = new Lid("Sammy", "Neels") { Id = 1, Tak = tak };
            
            dbContext.Takken.Add(tak);
            dbContext.Leden.Add(lid);
            dbContext.Straten.Add(basisStraat);
            dbContext.Straten.Add(straatForDelivery);
            dbContext.Scoutsjaren.Add(new Scoutsjaar(2024, 10) { Id = 1 });
            
            // Add setting for basis street
            dbContext.Instellingen.Add(new Instelling(InstellingenKeys.AanduidingBasisInStraten, basisStraat.Id.ToString()));
            await dbContext.SaveChangesAsync();
            
            var dbContextFactory = new InMemoryDbContextFactory(options);
            
            var service = new MockSintLeoWebsiteService
            {
                Bestellingen = new List<PendingOnlineBestellingDto>
                {
                    new()
                    {
                        Id = 1,
                        Naam = "Sammy Neels",
                        AantalPakken = 5,
                        Telefoon = "0123456789",
                        Opmerkingen = "Test Afhalen",
                        Betaald = true,
                        Geleverd = false,
                        // These are different from the basis street, but should be ignored for Afhalen
                        Straat = "Deliverystraat",
                        Postcode = "2000",
                        Nummer = "5",
                        Bus = "",
                        Lid = "Sammy Neels",
                        Tak = "Zeehondjes",
                        Levering = "Afhalen", // This is a pickup order
                        DatumAangemaakt = DateTime.Now,
                        PaymentStatus = "Paid",
                        PaymentMethod = "Paid"
                    }
                }
            };
            
            var importer = new OnlineOrderImporter(dbContextFactory, service, new TestLogger());
            
            // Act
            var result = await importer.GetPendingOnlineBestellingen(2024);
            
            // Assert: The bestelling should be created with the basis street, not the one from the order
            using var checkDb = new ApplicationDbContext(options);
            var bestelling = await checkDb.Bestellingen.FirstOrDefaultAsync();
            Assert.NotNull(bestelling);
            Assert.Equal(1, bestelling.OnlineBestellingId);
            Assert.Equal(basisStraat.Id, bestelling.StraatId); // Should use basis street
            Assert.NotEqual(straatForDelivery.Id, bestelling.StraatId);
        }

        [Fact]
        public async Task GetPendingOnlineBestellingen_Leveren_UsesNormalStreetMatching()
        {
            // Arrange: Use in-memory database
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            
            using var dbContext = new ApplicationDbContext(options);
            
            // Setup basis street setting (should NOT be used for Leveren)
            var basisStraat = new Straat("Basisstraat", "Basisstad") { Id = 100, PostNummer = 1000 };
            var straatForDelivery = new Straat("Deliverystraat", "Deliverystad") { Id = 101, PostNummer = 2000 };
            
            // Setup lid and tak
            var tak = new Tak("Zeehondjes") { Id = 1, Afkorting = "ZH" };
            var lid = new Lid("Sammy", "Neels") { Id = 1, Tak = tak };
            
            dbContext.Takken.Add(tak);
            dbContext.Leden.Add(lid);
            dbContext.Straten.Add(basisStraat);
            dbContext.Straten.Add(straatForDelivery);
            dbContext.Scoutsjaren.Add(new Scoutsjaar(2024, 10) { Id = 1 });
            
            // Add setting for basis street
            dbContext.Instellingen.Add(new Instelling(InstellingenKeys.AanduidingBasisInStraten, basisStraat.Id.ToString()));
            await dbContext.SaveChangesAsync();
            
            var dbContextFactory = new InMemoryDbContextFactory(options);
            
            var service = new MockSintLeoWebsiteService
            {
                Bestellingen = new List<PendingOnlineBestellingDto>
                {
                    new()
                    {
                        Id = 1,
                        Naam = "Sammy Neels",
                        AantalPakken = 5,
                        Telefoon = "0123456789",
                        Opmerkingen = "Test Leveren",
                        Betaald = true,
                        Geleverd = false,
                        Straat = "Deliverystraat",
                        Postcode = "2000",
                        Nummer = "5",
                        Bus = "",
                        Lid = "Sammy Neels",
                        Tak = "Zeehondjes",
                        Levering = "Leveren", // This is a delivery order (not Afhalen)
                        DatumAangemaakt = DateTime.Now,
                        PaymentStatus = "Paid",
                        PaymentMethod = "Paid"
                    }
                }
            };
            
            var importer = new OnlineOrderImporter(dbContextFactory, service, new TestLogger());
            
            // Act
            var result = await importer.GetPendingOnlineBestellingen(2024);
            
            // Assert: The bestelling should be created with the delivery street, NOT the basis street
            using var checkDb = new ApplicationDbContext(options);
            var bestelling = await checkDb.Bestellingen.FirstOrDefaultAsync();
            Assert.NotNull(bestelling);
            Assert.Equal(1, bestelling.OnlineBestellingId);
            Assert.Equal(straatForDelivery.Id, bestelling.StraatId); // Should use delivery street
            Assert.NotEqual(basisStraat.Id, bestelling.StraatId);
        }
        
        private class InMemoryDbContextFactory : IDbContextFactory<ApplicationDbContext>
        {
            private readonly DbContextOptions<ApplicationDbContext> _options;
            public InMemoryDbContextFactory(DbContextOptions<ApplicationDbContext> options) => _options = options;
            public ApplicationDbContext CreateDbContext() => new(_options);
        }
        
        private class MockSintLeoWebsiteService : SintLeoWebsiteService
        {
            public List<PendingOnlineBestellingDto> Bestellingen = new();
            public MockSintLeoWebsiteService() : base(new HttpClient(), new ConfigurationBuilder().Build(), null) { }
            public override async Task<IList<PendingOnlineBestellingDto>> GetOnlineBestelingen(int scoutsjaarBegin, DateTime? startDate = null)
                => Bestellingen;
        }
        
        private class TestLogger : ILogger<OnlineOrderImporter>
        {
            public IDisposable? BeginScope<TState>(TState state) => null;
            public bool IsEnabled(LogLevel logLevel) => false;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
        }
    }
}
