using System.Xml.Linq;
using System.Text;
using System.Security.Cryptography;

namespace XmlParser;

public sealed class EquipmentRecord
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required Dictionary<string, string> Properties { get; init; }
    public required string SourcePath { get; init; }
}

public sealed class XmlEquipmentParser
{
    public IReadOnlyList<EquipmentRecord> ParseFile(string filePath)
    {
        var list = new List<EquipmentRecord>();
        if (!File.Exists(filePath)) return list;

        var doc = XDocument.Load(filePath, LoadOptions.PreserveWhitespace);
        var equipments = doc.Descendants("equipment");
        foreach (var eq in equipments)
        {
            var name = (string?)eq.Attribute("name") ?? (string?)eq.Attribute("Name") ?? "Unknown Equipment";
            var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var prop in eq.Elements("property"))
            {
                // Supported shapes:
                // <property name="Max Torque">500 Nm</property>
                // <property key="Max Torque" unit="Nm">500</property>
                // <property><name>Max Torque</name><value>500 Nm</value></property>
                var key = (string?)prop.Attribute("name")
                          ?? (string?)prop.Attribute("key")
                          ?? prop.Element("name")?.Value
                          ?? string.Empty;

                if (string.IsNullOrWhiteSpace(key))
                {
                    continue;
                }

                var unit = (string?)prop.Attribute("unit");
                var value = prop.Element("value")?.Value?.Trim();
                if (string.IsNullOrWhiteSpace(value))
                {
                    value = prop.Value?.Trim();
                }

                if (!string.IsNullOrWhiteSpace(unit) && value != null && !value.Contains(unit, StringComparison.OrdinalIgnoreCase))
                {
                    value = $"{value} {unit}".Trim();
                }

                if (!string.IsNullOrWhiteSpace(value))
                {
                    properties[key.Trim()] = value.Trim();
                }
            }

            var id = CreateStableId(filePath, name);
            list.Add(new EquipmentRecord
            {
                Id = id,
                Name = name,
                Properties = properties,
                SourcePath = filePath
            });
        }

        return list;
    }

    public string FormatStructuredText(EquipmentRecord record)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Equipment: {record.Name}");
        foreach (var kvp in record.Properties.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            sb.AppendLine($"{kvp.Key}: {kvp.Value}");
        }
        return sb.ToString().Trim();
    }

    private static string CreateStableId(string sourcePath, string equipmentName)
    {
        var input = Encoding.UTF8.GetBytes($"{sourcePath}::{equipmentName}");
        var hash = SHA256.HashData(input);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
} 