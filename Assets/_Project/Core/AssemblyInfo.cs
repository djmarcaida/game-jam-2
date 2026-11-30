using System.Runtime.CompilerServices;

// The scaffold builder configures components through internal methods so the
// public API stays free of setters that would bypass validation.
[assembly: InternalsVisibleTo("KnownIssues.Core.Editor")]
[assembly: InternalsVisibleTo("KnownIssues.Core.Tests")]
