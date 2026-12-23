using System.Text.Json;

namespace DeviceOps.Collector;

public class FileOfflineQueue
{
    private readonly string _path;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public FileOfflineQueue(string path) => _path = path;

    public async Task<List<TelemetrySample>> LoadAsync()
    {
        if (!File.Exists(_path))
        {
            return new();
        }

        try
        {
            var json = await File.ReadAllTextAsync(_path);
            return JsonSerializer.Deserialize<List<TelemetrySample>>(json, JsonOptions) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public async Task SaveAsync(List<TelemetrySample> samples)
    {
        if (samples.Count == 0)
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
            return;
        }
        await File.WriteAllTextAsync(_path, JsonSerializer.Serialize(samples, JsonOptions));
    }
}