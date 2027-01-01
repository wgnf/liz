using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json.Serialization;

namespace Liz.Core.License.Contracts.Models;

/// <summary>
///     An object containing information about a license
/// </summary>
[ExcludeFromCodeCoverage] // DTO
public sealed class LicenseInformation
{
    private readonly List<string> _types = new();

    /// <summary>
    ///     Creates a new instance of <see cref="LicenseInformation" />
    /// </summary>
    public LicenseInformation()
    {
        Url = string.Empty;
        Text = string.Empty;
    }

    /// <summary>
    ///     Distinct license types in declaration order, including any + suffix or WITH exception.
    /// </summary>
    /// <example>MIT</example>
    public IEnumerable<string> Types => ParsedExpression?.Types ?? _types;

    /// <summary>
    ///     The original compound license expression, including the operators between <see cref="Types"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Expression => ParsedExpression?.Text;

    internal LicenseExpression? ParsedExpression { get; set; }

    internal string DisplayTypes => Expression ?? string.Join(", ", Types);

    /// <summary>
    ///     The URL of the license
    /// </summary>
    /// <example>https://licenses.nuget.org/MIT</example>
    public string Url { get; set; }

    /// <summary>
    ///     The raw license text of that license
    /// </summary>
    public string Text { get; set; }

    /// <summary>
    ///     Provides a string that represents this instance
    /// </summary>
    /// <returns>A string representing this instance</returns>
    public override string ToString()
    {
        var builder = new StringBuilder();

        builder.Append(nameof(LicenseInformation));
        builder.Append(" { ");
        builder.Append($"{nameof(Types)}={DisplayTypes}, ");
        builder.Append($"{nameof(Url)}={Url}");
        // leaving out 'Text' because it can be quite long
        builder.Append(" }");

        var objectString = builder.ToString();
        return objectString;
    }

    internal void AddLicenseType(string licenseType)
    {
        if (string.IsNullOrWhiteSpace(licenseType))
        {
            throw new ArgumentException("Value cannot be null or whitespace.", nameof(licenseType));
        }

        // Inferred types must not add alternatives to a declared expression.
        if (ParsedExpression != null || _types.Contains(licenseType))
        {
            return;
        }

        _types.Add(licenseType);
    }
}
