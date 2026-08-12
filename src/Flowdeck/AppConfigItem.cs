namespace Flowdeck;

public class AppConfigItem
{
	public string FilePath { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	public string CustomIconPath { get; set; } = string.Empty;

	public int CustomIconIndex { get; set; }

	public string Arguments { get; set; } = string.Empty;

	public string WorkingDirectory { get; set; } = string.Empty;

	public bool RunAsAdministrator { get; set; }

	public bool LaunchMinimized { get; set; }

	public AppLaunchClickMode ClickMode { get; set; } = AppLaunchClickMode.Single;

	public bool IsSeparator { get; set; }

	public bool IsLink { get; set; }
}
