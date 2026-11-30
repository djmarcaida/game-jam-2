using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// A room's patch notes. The "Changes" list may lie; the "Known issues" list is always true.
    /// </summary>
    [Serializable]
    public sealed class PatchNote
    {
        [SerializeField] string version = "v1.0";
        [SerializeField] string title = "Patch notes";

        [Tooltip("What this version claims to change. May lie.")]
        [SerializeField, TextArea] string[] changes = Array.Empty<string>();

        [Tooltip("Always true. This is the honest channel the game's title refers to.")]
        [SerializeField, TextArea] string[] knownIssues = Array.Empty<string>();

        [Tooltip("Reading this note makes the Settings menu available.")]
        [SerializeField] bool unlocksSettings;

        /// <summary>Unity's serializer needs a parameterless constructor.</summary>
        public PatchNote()
        {
        }

        public PatchNote(string version, string title, IEnumerable<string> changes, IEnumerable<string> knownIssues, bool unlocksSettings)
        {
            if (string.IsNullOrWhiteSpace(version))
            {
                throw new ArgumentException("Patch note version must not be empty.", nameof(version));
            }

            this.version = version;
            this.title = title ?? "";
            this.changes = (changes ?? throw new ArgumentNullException(nameof(changes))).ToArray();
            this.knownIssues = (knownIssues ?? throw new ArgumentNullException(nameof(knownIssues))).ToArray();
            this.unlocksSettings = unlocksSettings;
        }

        public string Version => version;
        public string Title => title;
        public IReadOnlyList<string> Changes => Array.AsReadOnly(changes ?? Array.Empty<string>());
        public IReadOnlyList<string> KnownIssues => Array.AsReadOnly(knownIssues ?? Array.Empty<string>());
        public bool UnlocksSettings => unlocksSettings;

        public override string ToString() => $"{version} {title}";
    }
}
