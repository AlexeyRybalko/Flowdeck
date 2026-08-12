using System.Collections.Generic;

namespace Flowdeck;

public class TabConfigItem
{
	public string Name { get; set; } = string.Empty;

	public bool IsListView { get; set; }

	public bool IsGridView { get; set; }

	public TabType TabType { get; set; }

	public string NoteContent { get; set; } = string.Empty;

	public string NoteDocument { get; set; } = string.Empty;

	public List<AppConfigItem> Apps { get; set; } = new List<AppConfigItem>();
}
