using System.Text.Json;

try
{
    if (args.Length != 1) throw new ArgumentException("Pass one JSON input file");
    using var data = JsonDocument.Parse(File.ReadAllText(args[0]));
    CheckFields(data.RootElement);
    Console.WriteLine(JsonSerializer.Serialize(Analyze(data.RootElement)));
    return 0;
}
catch (Exception error) when (error is IOException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or OverflowException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static List<(string Name, decimal Voltage, int Current)> ReadPorts(JsonElement source)
{
    var rows = new List<(string Name, decimal Voltage, int Current)>();
    foreach (var item in source.EnumerateArray())
    {
        if (item.GetArrayLength() != 3) throw new ArgumentException("Each entry requires name, voltage, and current");
        string name = item[0].GetString() ?? "";
        decimal voltage = item[1].GetDecimal();
        int current = item[2].GetInt32();
        if (String.IsNullOrWhiteSpace(name) || voltage <= 0 || current <= 0 || rows.Any(row => row.Name == name))
            throw new ArgumentException("Invalid or duplicate entry");
        rows.Add((name,voltage,current));
    }
    return rows;
}

static void CheckFields(JsonElement node)
{
    if (node.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in node.EnumerateArray()) CheckFields(item);
    }
    else if (node.ValueKind == JsonValueKind.Object)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in node.EnumerateObject())
        {
            if (!keys.Add(field.Name)) throw new ArgumentException($"Duplicate field: {field.Name}");
            CheckFields(field.Value);
        }
    }
}

static object Analyze(JsonElement input)
{
    var pedals = ReadPorts(input.GetProperty("pedals"));
    var ports = ReadPorts(input.GetProperty("outputs"));
    var available = ports.OrderBy(port => port.Current).ThenBy(port => port.Name, StringComparer.Ordinal).ToList();
    var spare = new Dictionary<string, int>();
    var matches = new Dictionary<string,string>();
    var unassigned = new List<string>();
    foreach (var pedal in pedals.OrderByDescending(pedal => pedal.Current))
    {
        int index = available.FindIndex(port => port.Voltage == pedal.Voltage && port.Current >= pedal.Current);
        if (index < 0) { unassigned.Add(pedal.Name); continue; }
        spare.Add(pedal.Name, available[index].Current - pedal.Current);
        matches.Add(pedal.Name, available[index].Name);
        available.RemoveAt(index);
    }
    return new { spareCurrentMa = spare, matches, unassigned };
}
