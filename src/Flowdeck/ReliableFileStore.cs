using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Flowdeck;

public static class ReliableFileStore
{
	private static readonly UTF8Encoding Utf8WithoutBom = new(false);

	public static string GetBackupPath(string path) => path + ".bak";

	public static void WriteJson<T>(string path, T value, bool keepBackup = true, JsonSerializerOptions? options = null)
	{
		string json = JsonSerializer.Serialize(value, options);
		using (JsonDocument.Parse(json))
		{
		}
		WriteText(path, json, keepBackup);
	}

	public static void WriteText(string path, string contents, bool keepBackup = true)
	{
		string? directory = Path.GetDirectoryName(path);
		if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
		string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			using (FileStream stream = new(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
			using (StreamWriter writer = new(stream, Utf8WithoutBom, 4096, leaveOpen: true))
			{
				writer.Write(contents);
				writer.Flush();
				stream.Flush(flushToDisk: true);
			}

			if (!File.Exists(path))
			{
				File.Move(temporaryPath, path);
				return;
			}

			if (keepBackup)
			{
				try
				{
					File.Replace(temporaryPath, path, GetBackupPath(path), ignoreMetadataErrors: true);
					return;
				}
				catch (PlatformNotSupportedException)
				{
				}
				catch (IOException)
				{
				}
				File.Copy(path, GetBackupPath(path), overwrite: true);
			}

			File.Move(temporaryPath, path, overwrite: true);
		}
		finally
		{
			try
			{
				if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
			}
			catch
			{
			}
		}
	}

	public static bool TryReadJson<T>(string path, Func<T, bool> validator, out T? value, out bool recoveredFromBackup, JsonSerializerOptions? options = null)
	{
		recoveredFromBackup = false;
		if (TryReadCandidate(path, validator, options, out value))
		{
			EnsureInitialBackup(path);
			return true;
		}

		string backupPath = GetBackupPath(path);
		if (!TryReadCandidate(backupPath, validator, options, out value)) return false;
		recoveredFromBackup = true;
		PreserveCorruptPrimary(path);
		WriteText(path, File.ReadAllText(backupPath, Utf8WithoutBom), keepBackup: false);
		return true;
	}

	private static bool TryReadCandidate<T>(string path, Func<T, bool> validator, JsonSerializerOptions? options, out T? value)
	{
		value = default;
		try
		{
			if (!File.Exists(path)) return false;
			T? candidate = JsonSerializer.Deserialize<T>(File.ReadAllText(path, Utf8WithoutBom), options);
			if (candidate == null || !validator(candidate)) return false;
			value = candidate;
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static void EnsureInitialBackup(string path)
	{
		try
		{
			string backupPath = GetBackupPath(path);
			if (File.Exists(path) && !File.Exists(backupPath)) File.Copy(path, backupPath, overwrite: false);
		}
		catch
		{
		}
	}

	private static void PreserveCorruptPrimary(string path)
	{
		try
		{
			if (File.Exists(path)) File.Copy(path, path + ".corrupt", overwrite: true);
		}
		catch
		{
		}
	}
}
