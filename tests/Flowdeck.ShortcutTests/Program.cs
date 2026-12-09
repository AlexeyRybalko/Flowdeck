using System;
using System.Diagnostics;
using System.IO;
using Flowdeck;

internal static class Program
{
 [STAThread]
 private static void Main()
 {
  string fixture=Path.Combine(Path.GetTempPath(),"flowdeck-shortcut-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fixture);
  try {
  string target=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe");
  string sentinel=Path.Combine(fixture,"launched.txt");if(File.Exists(sentinel))File.Delete(sentinel);
  string args="-NoProfile -NonInteractive -WindowStyle Hidden -Command \"Set-Content -LiteralPath '"+sentinel+"' -Value 'SHORTCUT_ARGUMENTS_OK'\"";
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
  string path=Path.Combine(fixture,"Hermes-like.lnk");dynamic link=shell.CreateShortcut(path);
  link.TargetPath=target;link.Arguments=args;link.WorkingDirectory=fixture;link.WindowStyle=7;link.Save();
  ShortcutLaunchOptions options=ShortcutLaunchOptions.Read((object)shell.CreateShortcut(path));
  AppItem app=new(){FilePath=target};options.ApplyTo(app);
  if(app.Arguments!=args||app.WorkingDirectory!=fixture||!app.LaunchMinimized)throw new Exception("Imported launch options were lost");
  if(!options.Matches(app,target))throw new Exception("Identical shortcut not recognized");
  if(options.Matches(new AppItem{FilePath=target,Arguments="-Command exit",WorkingDirectory=fixture},target))throw new Exception("Different command treated as duplicate");
  if(options.Matches(new AppItem{FilePath=target,Arguments=args,WorkingDirectory=Path.GetTempPath()},target))throw new Exception("Different working directory treated as duplicate");
  string exportedPath=Path.Combine(fixture,"Exported.lnk");dynamic exported=shell.CreateShortcut(exportedPath);exported.TargetPath=target;
  new ShortcutLaunchOptions(app.Arguments,app.WorkingDirectory,app.LaunchMinimized).Write((object)exported,Environment.SystemDirectory);exported.Save();
  ShortcutLaunchOptions roundtrip=ShortcutLaunchOptions.Read((object)shell.CreateShortcut(exportedPath));
  if(roundtrip!=options)throw new Exception("Export changed shortcut metadata");
  using Process launched=Process.Start(new ProcessStartInfo(app.FilePath,app.Arguments){UseShellExecute=true,WorkingDirectory=app.WorkingDirectory,WindowStyle=ProcessWindowStyle.Hidden})!;
  if(launched==null||!launched.WaitForExit(10000)||launched.ExitCode!=0)throw new Exception("Imported command did not finish successfully");
  if(!File.Exists(sentinel)||!File.ReadAllText(sentinel).Contains("SHORTCUT_ARGUMENTS_OK"))throw new Exception("Imported command did not execute");
  Console.WriteLine("SHORTCUT_IMPORT_EXPORT_ARGUMENTS_CWD_LAUNCH_PASS");
  } finally {
   string parent=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
   if(Directory.GetParent(fixture)!.FullName.Equals(parent,StringComparison.OrdinalIgnoreCase))Directory.Delete(fixture,true);
  }
 }
}
