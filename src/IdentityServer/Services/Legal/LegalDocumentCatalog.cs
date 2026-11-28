using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityServer.Models.Enums;

namespace IdentityServer.Services.Legal
{
    public sealed class LegalSection
    {
        public string Title { get; set; }
        public List<string> Paragraphs { get; set; } = new List<string>();
        public List<string> Items { get; set; } = new List<string>();
    }

    public sealed class LegalDocument
    {
        public string DocumentType { get; set; }
        public string Title { get; set; }
        public string Version { get; set; }
        public string LastUpdated { get; set; }
        public List<LegalSection> Sections { get; set; } = new List<LegalSection>();

        public string ContentHash { get; set; }
    }

    public static class LegalDocumentCatalog
    {
        private static readonly Lazy<IReadOnlyDictionary<string, LegalDocument>> Documents =
            new Lazy<IReadOnlyDictionary<string, LegalDocument>>(Load);

        public static LegalDocument Find(string documentType) =>
            documentType != null && Documents.Value.TryGetValue(documentType, out var document) ? document : null;

        private static IReadOnlyDictionary<string, LegalDocument> Load()
        {
            var assembly = typeof(LegalDocumentCatalog).Assembly;
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var documents = new Dictionary<string, LegalDocument>(StringComparer.Ordinal);

            foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("Legal.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)))
            {
                using var stream = assembly.GetManifestResourceStream(name);
                var document = JsonSerializer.Deserialize<LegalDocument>(stream!, options);
                document.ContentHash = Hash(document);
                documents.Add(document.DocumentType, document);
            }

            foreach (var type in Enum.GetNames(typeof(ConsentDocumentType)))
            {
                if (!documents.ContainsKey(type))
                    throw new InvalidOperationException($"Hukuki doküman eksik: {type}");
            }

            return documents;
        }

        private static string Hash(LegalDocument document)
        {
            var text = string.Join("\n", new[] { document.Title }.Concat(document.Sections.SelectMany(section =>
                new[] { section.Title }.Concat(section.Paragraphs).Concat(section.Items))));
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        }
    }
}
