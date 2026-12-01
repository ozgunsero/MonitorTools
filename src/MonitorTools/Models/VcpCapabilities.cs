using System.Globalization;

namespace MonitorTools.Models;

/// <summary>
/// DDC/CI capabilities string'inin ayrıştırılmış hali. Örnek:
/// (prot(monitor)type(lcd)model(VG248)cmds(01 02 03)vcp(10 12 14(05 06 08 0B) 60(03 11 0F) 62)mccs_ver(2.1))
/// </summary>
public sealed class VcpCapabilities
{
    private readonly Dictionary<byte, IReadOnlyList<uint>> _features;

    private VcpCapabilities(string raw, string? model, Dictionary<byte, IReadOnlyList<uint>> features)
    {
        Raw = raw;
        Model = model;
        _features = features;
    }

    public string Raw { get; }

    /// <summary>model(...) bölümü; ör. "VG248", "A32 V1.3".</summary>
    public string? Model { get; }

    /// <summary>Monitörün yayınladığı tüm VCP kodları (sıralı).</summary>
    public IReadOnlyList<byte> Codes => _features.Keys.Order().ToArray();

    public bool Supports(byte code) => _features.ContainsKey(code);

    /// <summary>Kodun "Possible Values" listesi; sürekli (continuous) kodlarda boştur.</summary>
    public IReadOnlyList<uint> GetValues(byte code) =>
        _features.TryGetValue(code, out var values) ? values : [];

    public static VcpCapabilities? Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var vcp = ExtractSection(raw, "vcp");
        if (vcp is null)
            return null;

        var model = ExtractSection(raw, "model")?.Trim();
        if (string.IsNullOrEmpty(model))
            model = null;

        return new VcpCapabilities(raw, model, ParseVcpSection(vcp));
    }

    /// <summary>"name( ... )" bölümünün içeriğini, iç içe parantezleri dengeleyerek döndürür.</summary>
    private static string? ExtractSection(string caps, string name)
    {
        var search = 0;
        while (search < caps.Length)
        {
            var index = caps.IndexOf(name, search, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
                return null;

            // "vcp" ararken "vcpname(" gibi başka bir anahtara takılmamak için sınır kontrolü.
            var boundaryOk = index == 0 || !char.IsLetterOrDigit(caps[index - 1]) && caps[index - 1] != '_';
            var open = index + name.Length;
            while (open < caps.Length && caps[open] == ' ')
                open++;

            if (boundaryOk && open < caps.Length && caps[open] == '(')
            {
                var depth = 0;
                for (var i = open; i < caps.Length; i++)
                {
                    if (caps[i] == '(') depth++;
                    else if (caps[i] == ')' && --depth == 0)
                        return caps.Substring(open + 1, i - open - 1);
                }

                // Kapanmayan parantez: kalan her şeyi al.
                return caps[(open + 1)..];
            }

            search = index + name.Length;
        }

        return null;
    }

    /// <summary>
    /// "10 12 14(05 06 08 0B) 60(03 11 0F)" → kod → olası değerler.
    /// Kodlar ve değerler iki haneli hex'tir; bazı monitörler boşluk koymadığı için
    /// boşluğa göre değil iki haneli parçalara göre okunur.
    /// </summary>
    private static Dictionary<byte, IReadOnlyList<uint>> ParseVcpSection(string vcp)
    {
        var result = new Dictionary<byte, IReadOnlyList<uint>>();
        var i = 0;
        byte? current = null;

        while (i < vcp.Length)
        {
            var c = vcp[i];

            if (c == '(' && current is byte owner)
            {
                var values = new List<uint>();
                var depth = 1;
                i++;
                while (i < vcp.Length && depth > 0)
                {
                    if (vcp[i] == '(') { depth++; i++; }
                    else if (vcp[i] == ')') { depth--; i++; }
                    else if (depth == 1 && TryReadHexByte(vcp, i, out var value)) { values.Add(value); i += 2; }
                    else i++;
                }

                result[owner] = values;
                current = null;
                continue;
            }

            if (TryReadHexByte(vcp, i, out var code))
            {
                current = code;
                result.TryAdd(code, []);
                i += 2;
                continue;
            }

            i++;
        }

        return result;
    }

    private static bool TryReadHexByte(string text, int index, out byte value)
    {
        value = 0;
        return index + 1 < text.Length
               && Uri.IsHexDigit(text[index])
               && Uri.IsHexDigit(text[index + 1])
               && byte.TryParse(text.AsSpan(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }
}
