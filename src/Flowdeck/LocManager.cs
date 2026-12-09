using System;
using System.Collections.Generic;
using System.Windows;

namespace Flowdeck;

public static class LocManager
{
	public static readonly Dictionary<string, string> AvailableLanguages = new()
	{
		["ru"] = "Русский",
		["en"] = "English"
	};

	private static Dictionary<string, string> _current = English();
	public static string CurrentLanguage { get; private set; } = "en";
	public static event EventHandler? LanguageChanged;

	public static void SetLanguage(string lang)
	{
		CurrentLanguage = lang == "ru" ? "ru" : "en";
		_current = CurrentLanguage == "ru" ? Russian() : English();
		if (Application.Current != null)
		{
			ResourceDictionary dictionary = new();
			foreach (var pair in _current) dictionary[pair.Key] = pair.Value;
			Application.Current.Resources.MergedDictionaries.Clear();
			Application.Current.Resources.MergedDictionaries.Add(dictionary);
		}
		LanguageChanged?.Invoke(null, EventArgs.Empty);
	}

	public static string GetString(string key) => _current.TryGetValue(key, out string? value) ? value : key;

	private static Dictionary<string, string> English() => new()
	{
		["Loc_Title"]="Flowdeck", ["Loc_MenuAdd"]="Add program…", ["Loc_MenuAddLink"]="Add link…", ["Loc_MenuAddSeparator"]="Add divider…", ["Loc_MenuSettings"]="Settings…", ["Loc_MenuLock"]="Lock / unlock layout",
		["Lock_Open"]="Layout unlocked", ["Lock_Closed"]="Layout locked", ["Lock_Size"]="Lock window size", ["Lock_Position"]="Lock window position", ["Lock_Order"]="Lock icon and tab order", ["Lock_Structure"]="Lock layout contents", ["Lock_Active"]="Active restrictions: {0}", ["Lock_None"]="No restrictions selected",
		["Loc_MenuRestartAdmin"]="Restart as administrator", ["Loc_MenuRestartNormal"]="Restart normally", ["Loc_MenuExit"]="Close launcher",
		["Loc_View"]="View", ["Loc_Icons"]="Icons", ["Loc_Grid"]="Icon grid", ["Loc_List"]="List", ["Loc_RenameTab"]="Rename tab", ["Loc_DeleteTab"]="Delete tab", ["Loc_AddTabTip"]="Add tab",
		["Loc_AppRename"]="Rename", ["Loc_AppChangeIcon"]="Change icon…", ["Loc_AppLocation"]="Open location", ["Loc_AppProperties"]="Properties", ["Loc_AppCopyPath"]="Copy path", ["Loc_AppDelete"]="Delete", ["Loc_AppSymlink"]="Create symbolic link", ["Loc_AppLaunchOptions"]="Launch options…",
		["Loc_SettingsTitle"]="Launcher settings", ["Loc_Settings"]="Settings", ["Loc_CompactMode"]="Collapse to capsule", ["Loc_Lang"]="Application language", ["Loc_VisualGroup"]="Appearance", ["Loc_BehaviorGroup"]="Behavior", ["Loc_DataGroup"]="Data",
		["Loc_IconSize"]="Icon size", ["Loc_IconSpacing"]="Item spacing", ["Loc_GridWidth"]="Grid width", ["Loc_ListWidth"]="List width", ["Loc_LabelIcon"]="Grid label length", ["Loc_LabelList"]="List label length", ["Loc_Hover"]="Hover scale", ["Loc_BgColor"]="Background color", ["Loc_BgOpacity"]="Background opacity", ["Loc_LabelColor"]="Label color",
		["Loc_StartMin"]="Start in compact mode", ["Loc_ShowLabels"]="Show icon labels", ["Loc_IconTwoLines"]="Two-line icon labels", ["Loc_ListTwoLines"]="Two-line list labels", ["Loc_AlwaysOnTop"]="Always on top", ["Loc_Startup"]="Run at Windows startup", ["Loc_RunAdmin"]="Run as administrator", ["Loc_Hotkey"]="Show / capsule hotkey", ["Loc_Config"]="Applications configuration", ["Loc_Import"]="Import", ["Loc_Export"]="Export", ["Loc_CloseSettings"]="Close settings",
		["Loc_MsgCantDeleteTab"]="The only tab cannot be deleted.", ["Loc_MsgConfirmDeleteTab"]="Delete tab", ["Loc_MsgError"]="Error", ["Loc_MsgIconError"]="The selected icon could not be loaded.", ["Loc_MsgSymlinkExists"]="A file or folder with this name already exists.", ["Loc_MsgSymlinkSuccess"]="Symbolic link created.", ["Loc_MsgImportSuccess"]="Configuration imported.", ["Loc_MsgExportSuccess"]="Configuration exported.",
		["Search_Placeholder"]="Search…", ["Search_ToolTip"]="Search your shortcuts and Windows apps", ["Search_Clear"]="Clear search", ["Search_ResultCount"]="Found: {0}", ["Search_NoResults"]="Nothing found",
		["Search_WindowsAppsLoading"]="Loading Windows apps…", ["Search_WindowsAppMissing"]="Windows could not find this app.",
		["Selection_Count"]="Selected: {0}", ["Selection_Move"]="Move", ["Selection_Delete"]="Delete", ["Selection_Clear"]="Clear selection", ["Selection_DeleteConfirm"]="Delete selected items ({0})?",
		["Tabs_ScrollLeft"]="Scroll tabs left", ["Tabs_ScrollRight"]="Scroll tabs right", ["Hotkeys_Active"]="Active", ["Hotkeys_Conflict"]="This combination is already used by another application. The previous combination remains active.",
		["LaunchOptions_Title"]="Launch options", ["LaunchOptions_Arguments"]="Arguments", ["LaunchOptions_WorkingDirectory"]="Working directory", ["LaunchOptions_RunAsAdmin"]="Run as administrator", ["LaunchOptions_Minimized"]="Start minimized (best effort)", ["LaunchOptions_ClickMode"]="Launch with", ["LaunchOptions_SingleClick"]="Single click", ["LaunchOptions_DoubleClick"]="Double click", ["Common_Cancel"]="Cancel", ["Common_Save"]="Save"
	};

	private static Dictionary<string, string> Russian()
	{
		Dictionary<string, string> d = English();
		d["Loc_MenuAdd"]="Добавить программу…"; d["Loc_MenuAddLink"]="Добавить ссылку…"; d["Loc_MenuAddSeparator"]="Добавить разделитель…"; d["Loc_MenuSettings"]="Настройки…"; d["Loc_MenuLock"]="Заблокировать / разблокировать раскладку"; d["Loc_MenuRestartAdmin"]="Перезапустить от администратора"; d["Loc_MenuRestartNormal"]="Перезапустить без прав администратора"; d["Loc_MenuExit"]="Закрыть лаунчер";
		d["Lock_Open"]="Раскладка разблокирована"; d["Lock_Closed"]="Раскладка заблокирована"; d["Lock_Size"]="Блокировать изменение размера окна"; d["Lock_Position"]="Блокировать положение окна"; d["Lock_Order"]="Блокировать порядок ярлыков и вкладок"; d["Lock_Structure"]="Блокировать изменение состава"; d["Lock_Active"]="Активные ограничения: {0}"; d["Lock_None"]="Ограничения не выбраны";
		d["Loc_View"]="Вид"; d["Loc_Icons"]="Иконки"; d["Loc_Grid"]="Сетка"; d["Loc_List"]="Список"; d["Loc_RenameTab"]="Переименовать вкладку"; d["Loc_DeleteTab"]="Удалить вкладку"; d["Loc_AddTabTip"]="Добавить вкладку";
		d["Loc_AppRename"]="Переименовать"; d["Loc_AppChangeIcon"]="Сменить иконку…"; d["Loc_AppLocation"]="Открыть расположение"; d["Loc_AppProperties"]="Свойства"; d["Loc_AppCopyPath"]="Копировать путь"; d["Loc_AppDelete"]="Удалить"; d["Loc_AppSymlink"]="Создать символическую ссылку"; d["Loc_AppLaunchOptions"]="Параметры запуска…";
		d["Loc_SettingsTitle"]="Настройки лаунчера"; d["Loc_Settings"]="Настройки"; d["Loc_CompactMode"]="Свернуть в капсулу"; d["Loc_Lang"]="Язык приложения"; d["Loc_VisualGroup"]="Внешний вид"; d["Loc_BehaviorGroup"]="Поведение"; d["Loc_DataGroup"]="Данные";
		d["Loc_IconSize"]="Размер иконок"; d["Loc_IconSpacing"]="Расстояние между элементами"; d["Loc_GridWidth"]="Ширина сетки"; d["Loc_ListWidth"]="Ширина списка"; d["Loc_LabelIcon"]="Длина подписи в сетке"; d["Loc_LabelList"]="Длина подписи в списке"; d["Loc_Hover"]="Увеличение при наведении"; d["Loc_BgColor"]="Цвет фона"; d["Loc_BgOpacity"]="Прозрачность фона"; d["Loc_LabelColor"]="Цвет подписей";
		d["Loc_StartMin"]="Запускать в компактном режиме"; d["Loc_ShowLabels"]="Показывать подписи иконок"; d["Loc_IconTwoLines"]="Подписи иконок в две строки"; d["Loc_ListTwoLines"]="Подписи списка в две строки"; d["Loc_AlwaysOnTop"]="Поверх остальных окон"; d["Loc_Startup"]="Запускать вместе с Windows"; d["Loc_RunAdmin"]="Запускать от администратора"; d["Loc_Hotkey"]="Клавиша показа / капсулы"; d["Loc_Config"]="Конфигурация приложений"; d["Loc_Import"]="Импорт"; d["Loc_Export"]="Экспорт"; d["Loc_CloseSettings"]="Закрыть настройки";
		d["Loc_MsgCantDeleteTab"]="Нельзя удалить единственную вкладку."; d["Loc_MsgConfirmDeleteTab"]="Удалить вкладку"; d["Loc_MsgError"]="Ошибка"; d["Loc_MsgIconError"]="Не удалось загрузить выбранную иконку."; d["Loc_MsgSymlinkExists"]="Файл или папка с таким именем уже существует."; d["Loc_MsgSymlinkSuccess"]="Символическая ссылка создана."; d["Loc_MsgImportSuccess"]="Конфигурация импортирована."; d["Loc_MsgExportSuccess"]="Конфигурация экспортирована.";
		d["Search_Placeholder"]="Поиск…"; d["Search_ToolTip"]="Поиск по ярлыкам и приложениям Windows"; d["Search_Clear"]="Очистить поиск"; d["Search_ResultCount"]="Найдено: {0}"; d["Search_NoResults"]="Ничего не найдено";
		d["Search_WindowsAppsLoading"]="Загрузка приложений Windows…"; d["Search_WindowsAppMissing"]="Windows не нашла это приложение.";
		d["Selection_Count"]="Выбрано: {0}"; d["Selection_Move"]="Переместить"; d["Selection_Delete"]="Удалить"; d["Selection_Clear"]="Снять выделение"; d["Selection_DeleteConfirm"]="Удалить выбранные элементы ({0})?";
		d["Tabs_ScrollLeft"]="Прокрутить вкладки влево"; d["Tabs_ScrollRight"]="Прокрутить вкладки вправо"; d["Hotkeys_Active"]="Активна"; d["Hotkeys_Conflict"]="Комбинация уже занята другим приложением. Предыдущая комбинация осталась активной.";
		d["LaunchOptions_Title"]="Параметры запуска"; d["LaunchOptions_Arguments"]="Аргументы"; d["LaunchOptions_WorkingDirectory"]="Рабочая папка"; d["LaunchOptions_RunAsAdmin"]="Запускать от администратора"; d["LaunchOptions_Minimized"]="Запускать минимизированным (если возможно)"; d["LaunchOptions_ClickMode"]="Запускать"; d["LaunchOptions_SingleClick"]="Одинарным кликом"; d["LaunchOptions_DoubleClick"]="Двойным кликом"; d["Common_Cancel"]="Отмена"; d["Common_Save"]="Сохранить";
		return d;
	}
}
