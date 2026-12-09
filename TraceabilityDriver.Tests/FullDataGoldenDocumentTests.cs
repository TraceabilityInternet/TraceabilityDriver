using Newtonsoft.Json.Linq;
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

        private static string ReadGoldenJson()
        {
            using Stream stream = typeof(GDSTCapabilityTestService).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"The resource '{ResourceName}' was not found in the driver assembly.");
            using StreamReader reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }
}
