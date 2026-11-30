using System.Runtime.CompilerServices;

// The room builder and the tests configure components through internal methods so the
// public API stays free of setters that would bypass validation.
[assembly: InternalsVisibleTo("KnownIssues.Bots.Editor")]
[assembly: InternalsVisibleTo("KnownIssues.Bots.Tests")]
