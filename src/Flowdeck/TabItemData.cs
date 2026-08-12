using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Flowdeck;

public class TabItemData : INotifyPropertyChanged
{
	private string _name = string.Empty;

	private bool _isListView;

	private bool _isGridView;

	private TabType _tabType;

	private string _noteContent = string.Empty;

	private string _noteDocument = string.Empty;

	public string Name
	{
		get
		{
			return _name;
		}
		set
		{
			_name = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Name"));
		}
	}

	public bool IsListView
	{
		get
		{
			return _isListView;
		}
		set
		{
			_isListView = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsListView"));
		}
	}

	public bool IsGridView
	{
		get
		{
			return _isGridView;
		}
		set
		{
			_isGridView = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsGridView"));
		}
	}

	public TabType TabType
	{
		get
		{
			return _tabType;
		}
		set
		{
			_tabType = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("TabType"));
		}
	}

	public string NoteContent
	{
		get
		{
			return _noteContent;
		}
		set
		{
			_noteContent = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("NoteContent"));
		}
	}

	public string NoteDocument
	{
		get => _noteDocument;
		set
		{
			_noteDocument = value ?? string.Empty;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NoteDocument)));
		}
	}

	public ObservableCollection<AppItem> Apps { get; set; } = new ObservableCollection<AppItem>();

	public event PropertyChangedEventHandler? PropertyChanged;
}
