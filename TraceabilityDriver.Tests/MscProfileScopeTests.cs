using OpenTraceability.GDST.Events;
using OpenTraceability.Mappers;
using OpenTraceability.MSC.Events;
using OpenTraceability.Models.Events;

namespace TraceabilityDriver.Tests
{
    /// <summary>
    /// The MSC test fixtures switch the process to the MSC event profiles through <see cref="MscProfileScope"/>;
    /// every other fixture expects the GDST profiles. These tests prove that a shipping document reads as
    /// an MSC event inside the scope and as a GDST event again once the scope is disposed.
    /// </summary>
    [TestFixture]
    public class MscProfileScopeTests
    {
        private const string ShippingDocument = @"
        {
          ""@context"": [ ""https://ref.gs1.org/standards/epcis/epcis-context.jsonld"" ],
          ""type"": ""EPCISQueryDocument"",
          ""schemaVersion"": ""2.0"",
          ""creationDate"": ""2026-05-01T10:00:00Z"",
          ""epcisBody"": {
            ""queryResults"": {
              ""queryName"": ""SimpleEventQuery"",
              ""resultsBody"": {
                ""eventList"": [
                  {
                    ""type"": ""ObjectEvent"",
                    ""eventTime"": ""2026-05-01T10:00:00Z"",
                    ""eventTimeZoneOffset"": ""+00:00"",
                    ""eventID"": ""urn:uuid:22222222-2222-4222-8222-222222222222"",
                    ""action"": ""OBSERVE"",
                    ""bizStep"": ""shipping"",
                    ""epcList"": [],
                    ""quantityList"": [
                      {
                        ""epcClass"": ""urn:gdst:example.org:product:lot:class:scope.tuna.lot1"",
                        ""quantity"": 12.5,
                        ""uom"": ""KGM""
                      }
                    ]
                  }
                ]
              }
            }
          }
        }";

        [Test]
        public void Enter_RegistersMscShipping_ParsesShippingAsMscEvent()
        {
            using var scope = MscProfileScope.Enter();

            EPCISQueryDocument doc = OpenTraceabilityMappers.EPCISQueryDocument.JSON.Map(ShippingDocument);

            Assert.That(doc.Events.Single(), Is.InstanceOf<MSCShippingEvent>());
        }

        [Test]
        public void Dispose_RestoresGdstShipping_ParsesShippingAsGdstEvent()
        {
            List<string> before = OpenTraceability.Setup.Profiles.Select(p => p.ToString()).ToList();

            MscProfileScope.Enter().Dispose();

            EPCISQueryDocument doc = OpenTraceabilityMappers.EPCISQueryDocument.JSON.Map(ShippingDocument);
            List<string> after = OpenTraceability.Setup.Profiles.Select(p => p.ToString()).ToList();

            Assert.That(doc.Events.Single(), Is.InstanceOf<GDSTShippingEvent>());
            Assert.That(after, Is.EquivalentTo(before));
        }

        [Test]
        public void Enter_Twice_RegistersMscAgain()
        {
            MscProfileScope.Enter().Dispose();

            // The SDK's MSC setup is a no-op the second time; the scope has to bring the profiles back itself.
            using var second = MscProfileScope.Enter();

            EPCISQueryDocument doc = OpenTraceabilityMappers.EPCISQueryDocument.JSON.Map(ShippingDocument);

            Assert.That(doc.Events.Single(), Is.InstanceOf<MSCShippingEvent>());
        }

        [Test]
        public void Enter_Nested_Throws()
        {
            // The using disposes the first scope even when the assertion fails; otherwise the open flag
            // would stay set and the next test of this class would throw the same exception.
            using var first = MscProfileScope.Enter();

            Assert.Throws<InvalidOperationException>(() => MscProfileScope.Enter());
        }
    }
}
