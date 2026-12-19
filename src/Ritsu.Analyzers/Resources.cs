using System.Resources;
using Microsoft.CodeAnalysis;

namespace Ritsu.Analyzers;

/// <summary>
/// Access to the diagnostic texts in Resources.resx (English) and Resources.ja.resx (Japanese).
/// Roslyn resolves a <see cref="LocalizableResourceString"/> with the UI culture of the IDE or build.
/// </summary>
internal static class Resources
{
    private static readonly ResourceManager Manager =
        new("Ritsu.Analyzers.Resources", typeof(Resources).Assembly);

    public static LocalizableResourceString Localizable(string name) =>
        new(name, Manager, typeof(Resources));

    /// <summary>Creates a descriptor whose title, message and description come from "{id}Title" and so on.</summary>
    public static DiagnosticDescriptor Descriptor(string id, string category, DiagnosticSeverity severity) =>
        new(
            id: id,
            title: Localizable(id + "Title"),
            messageFormat: Localizable(id + "Message"),
            category: category,
            defaultSeverity: severity,
            isEnabledByDefault: true,
            description: Localizable(id + "Description"),
            helpLinkUri: $"https://github.com/ryuchan00/Ritsu#rules");
}
