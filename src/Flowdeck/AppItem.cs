using System.ComponentModel;
using System.Windows.Media.Imaging;

namespace Flowdeck;

public class AppItem : INotifyPropertyChanged
{
	private string _name = string.Empty;

	private BitmapSource? _iconSource;

	private int _maxLabelLength = 9;

	private int _maxLabelLengthList = 15;

	private bool _isSeparator;

	private bool _isLink;

	private bool _isMissing;

	private string _searchSourceTab = string.Empty;

	private bool _isSelected;

	private bool _isKeyboardFocused;

	public string FilePath { get; set; } = string.Empty;

	internal string? WindowsAppId { get; init; }

	public string CustomIconPath { get; set; } = string.Empty;

	public int CustomIconIndex { get; set; }

	public string Arguments { get; set; } = string.Empty;

	public string WorkingDirectory { get; set; } = string.Empty;

	public bool RunAsAdministrator { get; set; }

	public bool LaunchMinimized { get; set; }

	public AppLaunchClickMode ClickMode { get; set; } = AppLaunchClickMode.Single;

	public bool IsSelected
	{
		get => _isSelected;
		set
		{
			if (_isSelected == value)
			{
				return;
			}
			_isSelected = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsSelected"));
		}
	}

	public bool IsKeyboardFocused
	{
		get => _isKeyboardFocused;
		set
		{
			if (_isKeyboardFocused == value)
			{
				return;
			}
			_isKeyboardFocused = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsKeyboardFocused"));
		}
	}

	public bool IconTwoLines { get; set; } = true;

	public bool ListTwoLines { get; set; }

	public bool IsSeparator
	{
		get
		{
			return _isSeparator;
		}
		set
		{
			_isSeparator = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsSeparator"));
		}
	}

	public bool IsLink
	{
		get
		{
			return _isLink;
		}
		set
		{
			_isLink = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsLink"));
		}
	}

	public bool IsMissing
	{
		get
		{
			return _isMissing;
		}
		set
		{
			if (_isMissing != value)
			{
				_isMissing = value;
				this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsMissing"));
				this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("MissingMessage"));
			}
		}
	}

	public string MissingMessage => _isMissing ? (LocManager.CurrentLanguage == "ru" ? "Файл или папка не найдены. Нажмите, чтобы указать новое расположение." : "File or folder not found. Click to locate it.") : Name;

	public string SearchSourceTab
	{
		get => _searchSourceTab;
		set
		{
			if (_searchSourceTab == value)
			{
				return;
			}
			_searchSourceTab = value ?? string.Empty;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("SearchSourceTab"));
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("DisplayName"));
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("DisplayNameList"));
		}
	}

	public int MaxLabelLength
	{
		get
		{
			return _maxLabelLength;
		}
		set
		{
			_maxLabelLength = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("DisplayName"));
		}
	}

	public int MaxLabelLengthList
	{
		get
		{
			return _maxLabelLengthList;
		}
		set
		{
			_maxLabelLengthList = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("DisplayNameList"));
		}
	}

	public string DisplayName
	{
		get
		{
			if (_isSeparator)
			{
				return _name;
			}
			if (string.IsNullOrEmpty(_name))
			{
				return string.Empty;
			}
			int num = (IconTwoLines ? (_maxLabelLength * 2) : _maxLabelLength);
			if (_name.Length <= num)
			{
				return _name;
			}
			return _name.Substring(0, num) + "..";
		}
	}

	public string DisplayNameList
	{
		get
		{
			if (_isSeparator)
			{
				return _name;
			}
			if (string.IsNullOrEmpty(_name))
			{
				return string.Empty;
			}
			int num = (ListTwoLines ? (_maxLabelLengthList * 2) : _maxLabelLengthList);
			if (_name.Length <= num)
			{
				return _name;
			}
			return _name.Substring(0, num) + "..";
		}
	}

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
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("DisplayName"));
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("DisplayNameList"));
		}
	}

	public BitmapSource? IconSource
	{
		get
		{
			return _iconSource;
		}
		set
		{
			_iconSource = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IconSource"));
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;

	public void RefreshDisplayNames()
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("DisplayName"));
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("DisplayNameList"));
	}
}
