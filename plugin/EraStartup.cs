using System;
using System.IO;
using System.Xml;
using SabberStoneCore.Loader;

// Runs before the patch is selected, and cards load once per process: nothing here may touch a class that reads cards
// (LocalCardCatalog, LocalProfile, LocalShop, ...).
internal static class EraStartup
{
    internal static Action Prepare(OfflineLaunchContext launch, Action<string> log)
    {
        string format = ReadFormat(launch.ExpectedProfile());
        log("ERA_FORMAT " + (format ?? "today"));
        if (format == null) return null;
        var select = CampaignFormats.Prepare(format);
        return () => select();
    }

    internal static string ReadFormat(string profilePath)
    {
        try
        {
            if (!File.Exists(profilePath)) return null;
            using (var reader = XmlReader.Create(profilePath, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                IgnoreWhitespace = true, IgnoreComments = true }))
            {
                // Format must stay the first field of a save: only the start of the file is read.
                reader.MoveToContent();
                if (!reader.Read() || reader.NodeType != XmlNodeType.Element || reader.LocalName != "Format") return null;
                string format = reader.ReadElementContentAsString();
                return CampaignFormats.IsPast(format) ? format : null;
            }
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is XmlException) { return null; }
    }
}
