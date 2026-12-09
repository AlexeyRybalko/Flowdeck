#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Flowdeck;

internal static class WindowsAppCatalog
{
	internal const string AppsFolder = @"shell:AppsFolder";

	internal static Task<IReadOnlyList<AppItem>> ReadAsync()
	{
		TaskCompletionSource<IReadOnlyList<AppItem>> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
		Thread worker = new(() =>
		{
			try
			{
				completion.SetResult(Read());
			}
			catch (Exception exception)
			{
				completion.SetException(exception);
			}
		}) { IsBackground = true, Name = "Windows application catalog" };
		worker.SetApartmentState(ApartmentState.STA);
		worker.Start();
		return completion.Task;
	}

	private static IReadOnlyList<AppItem> Read()
	{
		List<AppItem> apps = new();
		object? shell = null;
		object? folder = null;
		object? items = null;
		try
		{
			shell = CreateShell();
			folder = ((dynamic)shell).NameSpace(AppsFolder);
			if (folder == null)
			{
				return apps;
			}
			items = ((dynamic)folder).Items();
			int count = ((dynamic)items).Count;
			for (int index = 0; index < count; index++)
			{
				object? item = null;
				try
				{
					item = ((dynamic)items).Item(index);
					if (item == null)
					{
						continue;
					}
					string id = ((dynamic)item).Path;
					string name = ((dynamic)item).Name;
					if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || id.StartsWith("::", StringComparison.Ordinal))
					{
						continue;
					}
					string? target = ((dynamic)item).ExtendedProperty("System.Link.TargetParsingPath") as string;
					bool isFile = Path.IsPathFullyQualified(id);
					if (isFile && !IsProgramFile(id))
					{
						continue;
					}
					string filePath = target != null && Path.IsPathFullyQualified(target) ? target : isFile ? id : string.Empty;
					if (IsUninstaller(filePath))
					{
						continue;
					}
					apps.Add(new AppItem
					{
						Name = name,
						WindowsAppId = id,
						FilePath = filePath,
						Arguments = ((dynamic)item).ExtendedProperty("System.Link.Arguments") as string ?? string.Empty
					});
				}
				catch (COMException exception)
				{
					Debug.WriteLine(exception);
				}
				finally
				{
					Release(item);
				}
			}
		}
		finally
		{
			Release(items);
			Release(folder);
			Release(shell);
		}
		return apps;
	}

	internal static void Launch(string id)
	{
		object? shell = null;
		object? folder = null;
		object? item = null;
		try
		{
			shell = CreateShell();
			folder = ((dynamic)shell).NameSpace(AppsFolder);
			item = folder == null ? null : ((dynamic)folder).ParseName(id);
			if (item == null)
			{
				throw new FileNotFoundException(LocManager.GetString("Search_WindowsAppMissing"));
			}
			((dynamic)item).InvokeVerb();
		}
		finally
		{
			Release(item);
			Release(folder);
			Release(shell);
		}
	}

	private static bool IsProgramFile(string path)
	{
		return Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".com" or ".bat" or ".cmd" or ".lnk" or ".appref-ms";
	}

	private static bool IsUninstaller(string path)
	{
		string fileName = Path.GetFileNameWithoutExtension(path);
		return fileName.Equals("uninstall", StringComparison.OrdinalIgnoreCase) ||
			(fileName.StartsWith("unins", StringComparison.OrdinalIgnoreCase) &&
			 fileName.Length == 8 && int.TryParse(fileName.AsSpan(5), out _));
	}

	private static object CreateShell()
	{
		return Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!)!;
	}

	private static void Release(object? value)
	{
		if (value != null)
		{
			Marshal.ReleaseComObject(value);
		}
	}
}
