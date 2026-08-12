using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Flowdeck;

public sealed class RestorePointInfo
{
	public string Id { get; set; } = string.Empty;
	public string DirectoryPath { get; set; } = string.Empty;
	public DateTime CreatedUtc { get; set; }
	public string Reason { get; set; } = string.Empty;
	public bool HasApps { get; set; }
	public bool HasSettings { get; set; }
	public string DisplayName => $"{CreatedUtc.ToLocalTime():dd.MM.yyyy HH:mm:ss} — {Reason}";
}

public sealed class RestorePointService
{
	private readonly string _directory;
	private readonly string _appsPath;
	private readonly string _settingsPath;

	public RestorePointService(string directory, string appsPath, string settingsPath)
	{
		_directory = directory;
		_appsPath = appsPath;
		_settingsPath = settingsPath;
	}

	public RestorePointInfo Create(string reason)
	{
		Directory.CreateDirectory(_directory);
		string safeReason = new string((reason ?? "manual").Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '-').ToArray());
		string id = $"{DateTime.UtcNow:yyyyMMddTHHmmssfffZ}_{safeReason}_{Guid.NewGuid():N}";
		string pointDirectory = Path.Combine(_directory, id);
		Directory.CreateDirectory(pointDirectory);
		RestorePointInfo info = new() { Id = id, DirectoryPath = pointDirectory, CreatedUtc = DateTime.UtcNow, Reason = reason ?? "manual" };
		if (File.Exists(_appsPath)) { File.Copy(_appsPath, Path.Combine(pointDirectory, "apps.json"), true); info.HasApps = true; }
		if (File.Exists(_settingsPath)) { File.Copy(_settingsPath, Path.Combine(pointDirectory, "settings.json"), true); info.HasSettings = true; }
		File.WriteAllText(Path.Combine(pointDirectory, "metadata.json"), JsonSerializer.Serialize(info));
		Prune();
		return info;
	}

	public IReadOnlyList<RestorePointInfo> List()
	{
		if (!Directory.Exists(_directory)) return Array.Empty<RestorePointInfo>();
		List<RestorePointInfo> result = new();
		foreach (string directory in Directory.GetDirectories(_directory))
		{
			try
			{
				string metadata = Path.Combine(directory, "metadata.json");
				RestorePointInfo? info = File.Exists(metadata) ? JsonSerializer.Deserialize<RestorePointInfo>(File.ReadAllText(metadata)) : null;
				info ??= new RestorePointInfo { Id = Path.GetFileName(directory), CreatedUtc = Directory.GetCreationTimeUtc(directory), Reason = "legacy" };
				info.DirectoryPath = directory;
				info.HasApps = File.Exists(Path.Combine(directory, "apps.json"));
				info.HasSettings = File.Exists(Path.Combine(directory, "settings.json"));
				result.Add(info);
			}
			catch { }
		}
		return result.OrderByDescending(point => point.CreatedUtc).ToArray();
	}

	public void Restore(RestorePointInfo point, bool apps, bool settings)
	{
		if (!apps && !settings) throw new InvalidOperationException("No components selected.");
		string appsSource = Path.Combine(point.DirectoryPath, "apps.json");
		string settingsSource = Path.Combine(point.DirectoryPath, "settings.json");
		if (apps && !File.Exists(appsSource)) throw new FileNotFoundException("Applications component is missing.", appsSource);
		if (settings && !File.Exists(settingsSource)) throw new FileNotFoundException("Settings component is missing.", settingsSource);
		byte[]? appsBytes = apps ? File.ReadAllBytes(appsSource) : null;
		byte[]? settingsBytes = settings ? File.ReadAllBytes(settingsSource) : null;
		if (appsBytes != null) _ = JsonDocument.Parse(appsBytes);
		if (settingsBytes != null) _ = JsonDocument.Parse(settingsBytes);
		RestorePointInfo rollback = Create("before-restore");
		try
		{
			if (appsBytes != null) File.WriteAllBytes(_appsPath, appsBytes);
			if (settingsBytes != null) File.WriteAllBytes(_settingsPath, settingsBytes);
		}
		catch
		{
			string rollbackApps = Path.Combine(rollback.DirectoryPath, "apps.json");
			string rollbackSettings = Path.Combine(rollback.DirectoryPath, "settings.json");
			if (apps && File.Exists(rollbackApps)) File.Copy(rollbackApps, _appsPath, true);
			if (settings && File.Exists(rollbackSettings)) File.Copy(rollbackSettings, _settingsPath, true);
			throw;
		}
	}

	private void Prune()
	{
		foreach (RestorePointInfo old in List().Skip(20))
		{
			try { Directory.Delete(old.DirectoryPath, true); } catch { }
		}
	}
}
