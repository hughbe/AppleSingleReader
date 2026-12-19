using System.ComponentModel;
using AppleSingleReader;
using Spectre.Console;
using Spectre.Console.Cli;

var app = new CommandApp();
app.Configure(config =>
{
    config.SetApplicationName("applesingle-dumper");
    config.AddCommand<InfoCommand>("info").WithDescription("Show an AppleSingle or AppleDouble file's header and entries.");
    config.AddCommand<ExtractCommand>("extract").WithDescription("Write an AppleSingle or AppleDouble file's forks to files.");
});

return app.Run(args);

sealed class InputSettings : CommandSettings
{
    [CommandArgument(0, "<input>")]
    [Description("The AppleSingle or AppleDouble file.")]
    public required string Input { get; init; }
}

sealed class ExtractSettings : CommandSettings
{
    [CommandArgument(0, "<input>")]
    [Description("The AppleSingle or AppleDouble file.")]
    public required string Input { get; init; }

    [CommandOption("-o|--output")]
    [Description("The folder to write to. Defaults to the current folder.")]
    public string? Output { get; init; }
}

static class Reader
{
    public static AppleSingleFile? Open(string path, out Stream? stream)
    {
        stream = null;
        if (!File.Exists(path))
        {
            AnsiConsole.MarkupLineInterpolated($"[red]File not found[/]: {path}");
            return null;
        }

        stream = File.OpenRead(path);
        try
        {
            return new AppleSingleFile(stream);
        }
        catch (ArgumentException ex)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Not an AppleSingle or AppleDouble file[/]: {ex.Message}");
            return null;
        }
    }
}

sealed class InfoCommand : Command<InputSettings>
{
    public override int Execute(CommandContext context, InputSettings settings, CancellationToken cancellationToken)
    {
        var file = Reader.Open(settings.Input, out var stream);
        using (stream)
        {
            if (file is null)
            {
                return 1;
            }

            var table = new Table().AddColumn("Field").AddColumn("Value");
            void Row(string name, object? value) => table.AddRow(Markup.Escape(name), Markup.Escape(value?.ToString() ?? "(none)"));
            Row("Kind", file.Kind);
            Row("Version", $"0x{file.Header.Version:X8}");
            Row("Home file system", file.Header.HomeFileSystem.Length > 0 ? file.Header.HomeFileSystem : null);
            Row("Real name", file.RealName);
            Row("Comment", file.Comment);
            if (file.FinderInfo is { } info)
            {
                Row("File type", info.FileType.ToString());
                Row("Creator", info.Creator.ToString());
                Row("Finder flags", $"0x{(ushort)info.FinderFlags:X4} ({info.FinderFlags})");
                Row("Icon position", $"({info.HorizontalPosition}, {info.VerticalPosition})");
                Row("Folder", info.Folder);
            }

            if (file.Dates is { } dates)
            {
                Row("Created", dates.Creation);
                Row("Modified", dates.Modification);
                Row("Backed up", dates.Backup);
                Row("Opened", dates.Access);
            }

            if (file.MacintoshAttributes is { } attributes)
            {
                Row("Macintosh attributes", $"0x{attributes:X8} (locked: {file.IsLocked}, protected: {file.IsProtected})");
            }

            AnsiConsole.Write(table);

            var entries = new Table().AddColumn("Entry").AddColumn("ID").AddColumn("Offset").AddColumn("Length");
            foreach (var entry in file.Entries)
            {
                entries.AddRow(Markup.Escape(entry.Id.ToString()), ((uint)entry.Id).ToString(), entry.Offset.ToString(), entry.Length.ToString());
            }

            AnsiConsole.Write(entries);

            if (file.ExtendedAttributes.Count > 0)
            {
                var xattrs = new Table().AddColumn("Extended attribute").AddColumn("Offset").AddColumn("Length");
                foreach (var attribute in file.ExtendedAttributes)
                {
                    xattrs.AddRow(Markup.Escape(attribute.Name), attribute.Offset.ToString(), attribute.Length.ToString());
                }

                AnsiConsole.Write(xattrs);
            }

            return 0;
        }
    }
}

sealed class ExtractCommand : Command<ExtractSettings>
{
    public override int Execute(CommandContext context, ExtractSettings settings, CancellationToken cancellationToken)
    {
        var file = Reader.Open(settings.Input, out var stream);
        using (stream)
        {
            if (file is null)
            {
                return 1;
            }

            string folder = settings.Output ?? Directory.GetCurrentDirectory();
            Directory.CreateDirectory(folder);
            string inputName = Path.GetFileName(settings.Input);
            if (inputName.StartsWith("._", StringComparison.Ordinal))
            {
                inputName = inputName[2..];
            }

            string name = SafeName(file.RealName ?? Path.GetFileNameWithoutExtension(inputName));
            string dataPath = Path.Combine(folder, name);
            if (file.TryGetEntry(AppleSingleEntryId.DataFork, out _))
            {
                using var data = File.Create(dataPath);
                long written = file.GetDataFork(data);
                AnsiConsole.MarkupLineInterpolated($"Wrote the data fork to {dataPath} ({written} bytes).");
            }

            if (file.TryGetEntry(AppleSingleEntryId.ResourceFork, out var resourceEntry) && resourceEntry.Length > 0)
            {
                string resourcePath = dataPath + ".rsrc";
                using var resource = File.Create(resourcePath);
                long written = file.GetResourceFork(resource);
                AnsiConsole.MarkupLineInterpolated($"Wrote the resource fork to {resourcePath} ({written} bytes).");
            }

            return 0;
        }
    }

    // Replaces characters no file system accepts, including ':' (the classic Mac OS separator) and '/'.
    private static string SafeName(string name)
    {
        var characters = name.ToCharArray();
        var invalid = Path.GetInvalidFileNameChars();
        for (int i = 0; i < characters.Length; i++)
        {
            if (Array.IndexOf(invalid, characters[i]) >= 0 || characters[i] is ':' or '/' or '\\' or '<' or '>' or '"' or '|' or '?' or '*')
            {
                characters[i] = '_';
            }
        }

        return new string(characters);
    }
}
