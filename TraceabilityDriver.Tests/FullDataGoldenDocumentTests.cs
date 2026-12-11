using Newtonsoft.Json.Linq;
using OpenTraceability.GDST;
using OpenTraceability.GDST.Events;
using OpenTraceability.Interfaces;
using OpenTraceability.Mappers;
using OpenTraceability.Models.Events;
using TraceabilityDriver.Services.GDST;

namespace TraceabilityDriver.Tests
{
    /// <summary>
    /// Guards the shape of the golden document FullData.json, which the full-data integration test compares
    /// the driver's output against: it must be the GDST 2.0 shape the capability test expects.
    /// </summary>
    [TestFixture]
    [Category("UnitTest")]
    public class FullDataGoldenDocumentTests
    {
        private const string ResourceName = "TraceabilityDriver.Services.GDST.FullData.json";

        /// <summary>
        /// Initializes the OpenTraceability GDST mappers once for the fixture, so the golden document parses
        /// into the GDST event classes the profile resolver recognizes.
        /// </summary>
        [OneTimeSetUp]
        public void OneTimeSetup()
        {
            OpenTraceability.GDST.Setup.Initialize();
        }

        /// <summary>
        /// GDST 2.0 master data carries neither owning_party nor informationProvider.
        /// </summary>
        [Test]
        public void FullData_MasterData_HasNoOwningPartyOrInformationProvider()
        {
            // Arrange
            JObject json = JObject.Parse(ReadGoldenJson());

            // Act
            List<string> partyAttributes = json.SelectTokens("$.epcisHeader.epcisMasterData.vocabularyList[*].vocabularyElementList[*]")
                .Select(e => (JObject)e)
                .SelectMany(e => (e["attributes"] as JArray ?? new JArray()).Select(a => $"{e["id"]} {a["id"]}"))
                .Where(s => s.EndsWith("urn:epcglobal:cbv:owning_party") || s.EndsWith("urn:epcglobal:cbv:mda#informationProvider"))
                .ToList();

            // Assert
            Assert.That(partyAttributes, Is.Empty, "GDST 2.0 master data must not carry owning_party or informationProvider");
        }

        /// <summary>
        /// In GDST 2.0 the immature harvest is a transformation of broodstock into a developing product at the
        /// hatchery, not a commission of the developing product.
        /// </summary>
        [Test]
        public void FullData_ImmatureHarvest_IsATransformationOfBroodstock()
        {
            // Arrange
            EPCISDocument doc = OpenTraceabilityMappers.EPCISDocument.JSON.Map(ReadGoldenJson());

            // Act
            List<IEvent> immatureHarvests = doc.Events
                .Where(e => GDSTEventProfileResolver.Resolve(e, doc) == GDSTEventProfile.ImmatureHarvest)
                .ToList();

            // Assert: exactly one immature harvest, and it is a transformation at the hatchery.
            Assert.That(immatureHarvests, Has.Count.EqualTo(1), "Exactly one event must resolve to ImmatureHarvest.");
            Assert.That(immatureHarvests[0], Is.InstanceOf<GDSTTransformationEvent>());
            GDSTTransformationEvent harvest = (GDSTTransformationEvent)immatureHarvests[0];
            Assert.Multiple(() =>
            {
                Assert.That(harvest.Location?.GLN?.ToString(), Is.EqualTo("urn:gdst:example.org:location:loc:solution.hatchery"));
                Assert.That(harvest.Products, Has.Exactly(1).Matches<EventProduct>(p => p.Type == EventProductType.Input && p.EPC.ToString().Contains(".broodstock.")), "one broodstock input");
                Assert.That(harvest.Products, Has.Exactly(1).Matches<EventProduct>(p => p.Type == EventProductType.Output && p.EPC.ToString().Contains(".fryling.")), "one fryling output");
                Assert.That(harvest.ILMD?.BroodstockSource, Is.EqualTo("domestic"));
                Assert.That(harvest.ILMD?.ProductionMethodForFishAndSeafoodCode, Is.EqualTo("AQUACULTURE"));
            });

            // Assert: the broodstock lot the harvest consumes is commissioned at the hatchery.
            Assert.That(doc.Events, Has.Exactly(1).Matches<IEvent>(e =>
                e.EventType == EventType.ObjectEvent
                && e.Action == EventAction.ADD
                && (e.BusinessStep?.ToString().EndsWith("commissioning", StringComparison.OrdinalIgnoreCase) ?? false)
                && e.Location?.GLN?.ToString() == "urn:gdst:example.org:location:loc:solution.hatchery"
                && e.Products.Any(p => p.Type == EventProductType.Reference && p.EPC.ToString().Contains(".broodstock."))),
                "the broodstock lot must be commissioned at the hatchery by an ObjectEvent ADD");
        }

        private static string ReadGoldenJson()
        {
            using Stream stream = typeof(GDSTCapabilityTestService).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"The resource '{ResourceName}' was not found in the driver assembly.");
            using StreamReader reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }
}
