using OpenTraceability;

namespace TraceabilityDriver.Tests
{
    /// <summary>
    /// Switches the process to the MSC event profiles for the length of a test fixture and back to the
    /// GDST profiles when it is disposed.
    /// </summary>
    /// <remarks>
    /// The SDK registers event profiles globally and only once per process:
    /// <c>OpenTraceability.MSC.Setup.Initialize()</c> replaces the GDST shipping, receiving and
    /// transformation profiles with the MSC ones (same event type, business step and action), and
    /// <c>OpenTraceability.GDST.Setup.Initialize()</c> returns early after its first call, so calling it
    /// again does not bring the GDST profiles back. This scope does it instead: it snapshots the GDST
    /// profiles the assembly <c>[SetUpFixture]</c> in <c>TraceabilityDriverTests.cs</c> registered, applies
    /// the MSC registration, and restores the snapshot on dispose. Restoring the snapshot also drops the
    /// profiles the MSC setup adds without a collision (the storage event and the three GDST 1.2 business
    /// steps), which is the GDST baseline every other fixture expects.
    /// The test project runs fixtures one after the other, so there is no lock. If a fixture that uses
    /// this scope is ever marked <c>[Parallelizable]</c>, mark it <c>[NonParallelizable]</c> instead.
    /// </remarks>
    public sealed class MscProfileScope : IDisposable
    {
        private static List<OpenTraceabilityEventProfile>? _gdstProfiles;
        private static List<OpenTraceabilityEventProfile>? _mscProfiles;
        private static bool _isOpen;

        private bool _isDisposed;

        private MscProfileScope()
        {
        }

        /// <summary>Registers the MSC event profiles until the returned scope is disposed.</summary>
        /// <exception cref="InvalidOperationException">A scope is already open.</exception>
        public static MscProfileScope Enter()
        {
            if (_isOpen)
            {
                throw new InvalidOperationException("An MSC profile scope is already open. Dispose it before entering another.");
            }

            // A no-op in this project, where the assembly SetUpFixture has already run; it keeps the scope
            // correct on its own.
            OpenTraceability.GDST.Setup.Initialize();

            _gdstProfiles ??= OpenTraceability.Setup.Profiles.ToList();

            if (_mscProfiles is null)
            {
                OpenTraceability.MSC.Setup.Initialize();
                _mscProfiles = OpenTraceability.Setup.Profiles.ToList();
            }
            else
            {
                // The SDK setup is a no-op after its first call, so the MSC profiles come from the snapshot.
                OpenTraceability.Setup.Profiles.Clear();
                OpenTraceability.Setup.Profiles.AddRange(_mscProfiles);
            }

            _isOpen = true;
            return new MscProfileScope();
        }

        /// <summary>Puts the GDST event profiles back.</summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            OpenTraceability.Setup.Profiles.Clear();
            OpenTraceability.Setup.Profiles.AddRange(_gdstProfiles!);

            _isOpen = false;
            _isDisposed = true;
        }
    }
}
