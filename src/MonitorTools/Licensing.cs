using System.IO;
using System.Reflection;
using MonitorTools.Localization;

namespace MonitorTools;

/// <summary>Uygulamada kullanılan bir üçüncü taraf bileşen ve lisansı.</summary>
public sealed record ThirdPartyComponent(
    string Name,
    string Version,
    string License,
    string Copyright,
    string Url,
    string ResourceName,
    string DescriptionTr,
    string DescriptionEn)
{
    public string Description => Loc.Pick(DescriptionTr, DescriptionEn);

    public string LicenseText => Licensing.ReadText(ResourceName);
}

/// <summary>Lisans metinleri exe içine gömülüdür (Licenses/*.txt).</summary>
public static class Licensing
{
    public const string ProjectLicense = "Apache License 2.0";

    public static string ProjectLicenseText => ReadText("Apache-2.0.txt");

    public static IReadOnlyList<ThirdPartyComponent> Components { get; } =
    [
        new("CommunityToolkit.Mvvm", "8.4.0", "MIT", "© .NET Foundation and Contributors",
            "https://github.com/CommunityToolkit/dotnet", "CommunityToolkit.Mvvm.txt",
            "MVVM altyapısı: gözlemlenebilir özellikler ve komutlar için kaynak üreteçleri.",
            "MVVM building blocks: source generators for observable properties and commands."),
        new(".NET Runtime", Environment.Version.ToString(3), "MIT", "© .NET Foundation and Contributors",
            "https://github.com/dotnet/runtime", "dotnet-runtime.txt",
            "Çalışma zamanı ve temel sınıf kitaplıkları (tek dosyalık yayına gömülüdür).",
            "Runtime and base class libraries (bundled into the single-file build)."),
        new("Windows Presentation Foundation", Environment.Version.ToString(3), "MIT", "© .NET Foundation and Contributors",
            "https://github.com/dotnet/wpf", "dotnet-wpf.txt",
            "Arayüz çerçevesi: pencereler, denetimler, veri bağlama.",
            "UI framework: windows, controls and data binding."),
        new("Windows Forms", Environment.Version.ToString(3), "MIT", "© .NET Foundation and Contributors",
            "https://github.com/dotnet/winforms", "dotnet-winforms.txt",
            "Yalnızca bildirim alanı (tepsi) simgesi için kullanılır.",
            "Used only for the notification area (tray) icon."),
    ];

    public static string ReadText(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"MonitorTools.Licenses.{resourceName}");
        if (stream is null)
            return string.Empty;

        using var reader = new StreamReader(stream);
        return Reflow(reader.ReadToEnd().Trim('\r', '\n'));
    }

    /// <summary>
    /// Lisans dosyalarındaki 80 sütunluk sabit satır sonlarını paragraf içinde birleştirir;
    /// böylece metin pencere genişliğine göre doğal biçimde kaydırılır. Girintiler ve
    /// boş satırlar (paragraf sınırları) korunur.
    /// </summary>
    internal static string Reflow(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var result = new List<string>();
        var paragraphIndent = 0;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            var trimmed = line.TrimStart();
            var indent = line.Length - trimmed.Length;
            var startsItem = trimmed.Length > 0 && (trimmed[0] == '(' || (char.IsDigit(trimmed[0]) && trimmed.Contains(". ")));

            if (result.Count > 0 && result[^1].Length > 0 && trimmed.Length > 0 && !startsItem && indent >= paragraphIndent)
            {
                result[^1] += " " + trimmed;
                continue;
            }

            paragraphIndent = indent;
            result.Add(line);
        }

        return string.Join(Environment.NewLine, result);
    }
}
