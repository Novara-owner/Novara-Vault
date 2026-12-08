using System.Text;
using Novara.Models;

namespace Novara.Services;

public class CsvImportResult
{
    public bool IsNovaraFormat { get; set; }
    public List<MemoEntry> Entries { get; set; } = new();
    public List<string?> GroupNames { get; set; } = new();
    public int SkippedCount { get; set; }
}

public static class CsvImportExportService
{
    private const string CsvHeader = "Group,Type,Name,URL,Username,Password,Notes";


    private const string ModelStarFieldLabel = "模型星标";


    private static readonly Dictionary<string, (string url, string user, string pass, string required)> TypeMapping = new()
    {
        ["邮箱"] = ("", "邮箱地址", "邮箱密码", "邮箱地址"),
        ["账户"] = ("网址", "账号", "密码", "账号"),
        ["API Key"] = ("URL", "", "API Key", "API Key"),
        ["网站"] = ("网址", "账号", "密码", "网址"),
        ["银行卡"] = ("", "卡号", "密码", "卡号"),
        ["WiFi"] = ("", "网络名", "密码", "网络名"),
        ["证件"] = ("", "证件号", "", "证件号"),
    };




    private static IReadOnlyDictionary<string, string[]> TypeFieldTemplates => MemoEntryTypes.FieldLabels;

    private static string GetFieldByLabel(List<EntryField> fields, string label)
    {
        if (string.IsNullOrEmpty(label)) return "";
        return fields.FirstOrDefault(f => f.Label == label)?.Value ?? "";
    }

    private static bool HasFieldValue(List<EntryField> fields, string label)
    {
        return !string.IsNullOrEmpty(GetFieldByLabel(fields, label));
    }




    public static string ExportMemoEntriesToCsv(List<MemoEntry> entries, List<MemoGroup> groups)
        => ExportMemoEntriesToCsv(entries, groups, out _);

    public static string ExportMemoEntriesToCsv(List<MemoEntry> entries, List<MemoGroup> groups, out int skipped)
    {



        var groupMap = new Dictionary<Guid, string>();
        foreach (var g in groups)
        {
            if (!groupMap.ContainsKey(g.Id)) groupMap[g.Id] = g.Name;
        }
        var sb = new StringBuilder();
        sb.AppendLine(CsvHeader);
        skipped = 0;

        foreach (var entry in entries)
        {
            if (entry.IsDeleted) continue;
            if (!HasRequiredField(entry)) { skipped++; continue; }

            var group = entry.GroupId.HasValue && groupMap.TryGetValue(entry.GroupId.Value, out var gname) ? gname : "";
            var (urlLabel, userLabel, passLabel, _) = TypeMapping.GetValueOrDefault(entry.Type, ("", "", "", ""));

            var url = GetFieldByLabel(entry.Fields, urlLabel);
            var user = string.IsNullOrEmpty(userLabel) ? entry.Name : GetFieldByLabel(entry.Fields, userLabel);
            var pass = GetFieldByLabel(entry.Fields, passLabel);

            var usedLabels = new HashSet<string> { urlLabel, userLabel, passLabel };
            var remainingFields = entry.Fields
                .Where(f => !string.IsNullOrEmpty(f.Label) && !usedLabels.Contains(f.Label) && !string.IsNullOrEmpty(f.Value))
                .Select(f => $"{f.Label}: {f.Value}");

            var notes = string.Join("\n", remainingFields);

            sb.AppendLine(string.Join(",",
                CsvEscape(group),
                CsvEscape(entry.Type),
                CsvEscape(entry.Name),
                CsvEscape(url),
                CsvEscape(user),
                CsvEscape(pass),
                CsvEscape(notes)));
        }

        return sb.ToString();
    }

    private static bool HasRequiredField(MemoEntry entry)
    {
        var (_, _, _, required) = TypeMapping.GetValueOrDefault(entry.Type, ("", "", "", ""));
        if (!string.IsNullOrEmpty(required))
            return HasFieldValue(entry.Fields, required);
        return !string.IsNullOrEmpty(entry.Name);
    }

    private static string CsvEscape(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";








        var probe = value.TrimStart();
        if (probe.Length > 0 && probe[0] is '=' or '+' or '-' or '@' or '\'')
            value = "'" + value;
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }







    private static string UnquoteFormulaPrefix(string value)
    {
        if (value.Length >= 2 && value[0] == '\'')
        {
            var probe = value[1..].TrimStart();
            if (probe.Length > 0 && probe[0] is '=' or '+' or '-' or '@' or '\'')
                return value[1..];
        }
        return value;
    }



    private static void UnquoteFormulaPrefixesInPlace(List<string> fields)
    {
        for (int i = 0; i < fields.Count; i++) fields[i] = UnquoteFormulaPrefix(fields[i]);
    }



    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var v in values)
            if (!string.IsNullOrEmpty(v)) return v;
        return "";
    }


    private static string HostFromUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        var s = url.Trim();
        if (Uri.TryCreate(s.Contains("://") ? s : "https://" + s, UriKind.Absolute, out var u))
            return u.Host;
        return s;
    }



    public static CsvImportResult ParseCsv(string csvText, string targetType)
    {
        var result = new CsvImportResult();
        var lines = SplitCsvLines(csvText);
        if (lines.Count < 2) return result;

        var header = ParseCsvLine(lines[0]);



        if (header.Count > 0 && header[0].StartsWith('\uFEFF'))
            header[0] = header[0].TrimStart('\uFEFF');

        result.IsNovaraFormat = header.Any(h => string.Equals(h.Trim(), "Group", StringComparison.OrdinalIgnoreCase))
                             && header.Any(h => string.Equals(h.Trim(), "Type", StringComparison.OrdinalIgnoreCase));

        for (int i = 1; i < lines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            var values = ParseCsvLine(lines[i]);





            if (result.IsNovaraFormat) UnquoteFormulaPrefixesInPlace(values);
            if (values.Count == 0) continue;

            var entry = BuildEntryFromCsvRow(header, values, result.IsNovaraFormat ? null : targetType, out var groupName);
            if (entry == null) { result.SkippedCount++; continue; }
            result.Entries.Add(entry);
            result.GroupNames.Add(groupName);
        }

        return result;
    }

    private static MemoEntry? BuildEntryFromCsvRow(List<string> header, List<string> values, string? forcedType, out string? groupName)
    {
        var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < header.Count && i < values.Count; i++)
            row[header[i].Trim()] = values[i];

        bool plainNotes = false;

        var group = row.GetValueOrDefault("Group");
        groupName = string.IsNullOrWhiteSpace(group) ? null : group.Trim();

        var type = forcedType ?? row.GetValueOrDefault("Type") ?? "";
        var name = row.GetValueOrDefault("Name") ?? "";
        var url = row.GetValueOrDefault("URL") ?? "";
        var username = row.GetValueOrDefault("Username") ?? row.GetValueOrDefault("Login Name") ?? "";
        var password = FirstNonEmpty(row.GetValueOrDefault("Password"), row.GetValueOrDefault("Login Password"));
        var notes = row.GetValueOrDefault("Notes") ?? row.GetValueOrDefault("Comments") ?? "";


        if (row.ContainsKey("Login Name"))
        {
            username = row["Login Name"];

            password = FirstNonEmpty(row.GetValueOrDefault("Password"), row.GetValueOrDefault("Login Password"));
            url = row.GetValueOrDefault("Web Site") ?? "";
            notes = row.GetValueOrDefault("Comments") ?? "";
            plainNotes = true;
            if (string.IsNullOrEmpty(name)) name = row.GetValueOrDefault("Account") ?? username;
        }

        if (row.ContainsKey("login_username"))
        {
            username = row["login_username"];
            password = row.GetValueOrDefault("login_password") ?? "";
            url = row.GetValueOrDefault("login_uri") ?? "";
            notes = row.GetValueOrDefault("notes") ?? "";
            plainNotes = true;
            if (string.IsNullOrEmpty(name)) name = row.GetValueOrDefault("name") ?? username;
            type = forcedType ?? row.GetValueOrDefault("type") ?? "";
        }







        if (row.ContainsKey("Item Name"))
        {

            plainNotes = true;
            name = row.GetValueOrDefault("Item Name") ?? "";
            username = FirstNonEmpty(row.GetValueOrDefault("Username"), row.GetValueOrDefault("Email"));
            password = row.GetValueOrDefault("Password") ?? "";
            url = row.GetValueOrDefault("Url") ?? "";
            notes = row.GetValueOrDefault("Note") ?? "";
        }
        else if (row.ContainsKey("Title"))
        {

            plainNotes = true;
            name = row.GetValueOrDefault("Title") ?? "";
            username = row.GetValueOrDefault("Username") ?? "";
            password = row.GetValueOrDefault("Password") ?? "";
            url = row.GetValueOrDefault("Url") ?? "";
            notes = row.GetValueOrDefault("Notes") ?? "";
        }
        else if (!row.ContainsKey("Group") && row.ContainsKey("username") && row.ContainsKey("url"))
        {
            plainNotes = true;
            username = row["username"];
            password = row.GetValueOrDefault("password") ?? "";
            url = row["url"];
            if (row.ContainsKey("httpRealm") || row.ContainsKey("formActionOrigin"))
            {
                name = HostFromUrl(url);
                notes = "";
            }
            else
            {
                name = row.GetValueOrDefault("name") ?? "";
                notes = "";
            }
        }

        if (string.IsNullOrEmpty(name)) name = username;
        if (string.IsNullOrEmpty(name)) return null;



        if (!TypeFieldTemplates.ContainsKey(type))
            type = forcedType ?? "自定义";

        var entry = new MemoEntry
        {
            GroupId = null,
            Type = string.IsNullOrEmpty(type) ? "自定义" : type,
            Name = name,
            KeyInfo = "",
            CreatedAt = DateTime.Now,
        };

        BuildFieldsForEntry(entry, type, url, username, password, notes, plainNotes: plainNotes);


        var totpColumn = row.GetValueOrDefault("TOTP");
        if (!string.IsNullOrEmpty(totpColumn) && !entry.Fields.Any(f => f.Label == "TOTP"))
            entry.Fields.Add(new EntryField { Label = "TOTP", Value = totpColumn.Trim(), CanCopy = false });
        if (!HasRequiredField(entry)) return null;

        return entry;
    }

    private static void BuildFieldsForEntry(MemoEntry entry, string type, string url, string username, string password, string notes, bool plainNotes = false)
    {
        if (!TypeFieldTemplates.TryGetValue(type, out var template))
        {
            entry.KeyInfo = notes;
            return;
        }

        if (template.Length == 0)
        {
            var infoValues = ParseCustomInfoValues(notes);
            entry.Fields = infoValues.Select(v => new EntryField { Label = "信息", Value = v, CanCopy = true }).ToList();
            entry.KeyInfo = infoValues.Count > 0 ? infoValues[0] : "";
            return;
        }

        entry.Fields = template.Select(label => new EntryField
        {
            Label = label,
            Value = MatchFieldValue(label, url, username, password),
            CanCopy = IsCopyableField(label, type),
        }).ToList();




        var notesFields = ParseNotesToFields(notes, template.Concat(new[] { "TOTP", ModelStarFieldLabel }));
        foreach (var f in entry.Fields)
        {
            if (!notesFields.TryGetValue(f.Label, out var v) || string.IsNullOrEmpty(v)) continue;



            if (string.IsNullOrEmpty(f.Value)) f.Value = v;
        }


        if (notesFields.TryGetValue("TOTP", out var totpSecret) && !string.IsNullOrEmpty(totpSecret)
            && !entry.Fields.Any(f => f.Label == "TOTP"))
            entry.Fields.Add(new EntryField { Label = "TOTP", Value = totpSecret, CanCopy = false });




        if (notesFields.TryGetValue(ModelStarFieldLabel, out var modelStars) && !string.IsNullOrEmpty(modelStars)
            && !entry.Fields.Any(f => f.Label == ModelStarFieldLabel))
            entry.Fields.Add(new EntryField { Label = ModelStarFieldLabel, Value = modelStars, CanCopy = false });




        if (!plainNotes && notesFields.Count == 0 && !string.IsNullOrWhiteSpace(notes)) plainNotes = true;



        if (plainNotes && notes.Length > 0)
        {
            foreach (var f in entry.Fields)
            {
                if (f.Label == "备注" && string.IsNullOrEmpty(f.Value)) { f.Value = notes; break; }
            }
        }





        var kiLabel = MemoFieldMask.KeyInfoLabelFor(type);
        entry.KeyInfo = entry.Fields.FirstOrDefault(f => f.Label == kiLabel)?.Value ?? "";
    }

    private static Dictionary<string, string> ParseNotesToFields(string notes, IEnumerable<string> knownLabels)
    {
        var map = new Dictionary<string, string>();
        var labelSet = new HashSet<string>(knownLabels, StringComparer.Ordinal);
        if (string.IsNullOrEmpty(notes)) return map;
        string? lastKey = null;
        foreach (var rawLine in notes.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();
            if (string.IsNullOrEmpty(line)) continue;
            var idx = line.IndexOf(':');


            if (idx > 0 && idx < line.Length - 1)
            {
                var label = line[..idx].Trim();
                if (labelSet.Contains(label))
                {
                    var value = line[(idx + 1)..].Trim();
                    if (!string.IsNullOrEmpty(value))
                    {




                        if (!map.TryAdd(label, value)) map[label] += "\n" + value;
                        else lastKey = label;
                        continue;
                    }
                    continue;
                }
            }
            if (lastKey != null)
            {


                map[lastKey] += "\n" + line;
            }
        }
        return map;
    }

    private static List<string> ParseCustomInfoValues(string notes)
    {
        var values = new List<string>();
        if (string.IsNullOrEmpty(notes)) return values;
        foreach (var rawLine in notes.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();
            if (string.IsNullOrEmpty(line)) continue;
            var idx = line.IndexOf(':');
            var value = idx > 0 && idx < line.Length - 1 ? line[(idx + 1)..].Trim() : line;
            if (!string.IsNullOrEmpty(value)) values.Add(value);
        }
        return values;
    }

    private static string MatchFieldValue(string fieldLabel, string url, string username, string password)
    {




        if (fieldLabel == "网址" || fieldLabel == "URL") return url;
        if (fieldLabel == "邮箱地址" || fieldLabel == "账号" || fieldLabel == "卡号" ||
            fieldLabel == "网络名" || fieldLabel == "证件号") return username;
        if (fieldLabel == "密码" || fieldLabel == "邮箱密码" || fieldLabel == "API Key") return password;
        return "";
    }



    private static readonly Dictionary<string, HashSet<string>> CopyableByType = new()
    {
        ["邮箱"]    = new(StringComparer.Ordinal) { "邮箱地址", "邮箱密码" },
        ["账户"]    = new(StringComparer.Ordinal) { "账号", "密码" },
        ["API Key"] = new(StringComparer.Ordinal) { "API Key", "URL", "模型 ID" },
        ["网站"]    = new(StringComparer.Ordinal) { "网址", "账号", "密码" },
        ["银行卡"]  = new(StringComparer.Ordinal) { "卡号", "CVV", "密码" },
        ["WiFi"]    = new(StringComparer.Ordinal) { "网络名", "密码" },
        ["证件"]    = new(StringComparer.Ordinal) { "证件号" },
    };

    private static bool IsCopyableField(string label, string type)
        => type == "自定义" || (CopyableByType.TryGetValue(type, out var set) && set.Contains(label));



    private static List<string> SplitCsvLines(string text)
    {
        var lines = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        foreach (var ch in text)
        {
            if (ch == '"') inQuotes = !inQuotes;
            if (ch == '\n' && !inQuotes)
            {
                lines.Add(sb.ToString().TrimEnd('\r'));
                sb.Clear();
            }
            else if (ch != '\r' || inQuotes)
            {
                sb.Append(ch);
            }
        }
        var last = sb.ToString().TrimEnd('\r');
        if (!string.IsNullOrWhiteSpace(last)) lines.Add(last);

        return lines;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == ',' && !inQuotes)
            {




                fields.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(ch);
            }
        }


                fields.Add(sb.ToString());
        return fields;
    }
}
