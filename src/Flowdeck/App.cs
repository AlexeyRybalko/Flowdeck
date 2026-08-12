using System;
using System.Threading;
using System.Windows;

namespace Flowdeck;

public partial class App : Application
{
	private static Mutex? _mutex;

	private static EventWaitHandle? _showEvent;

	protected override void OnStartup(StartupEventArgs e)
	{
		_mutex = new Mutex(initiallyOwned: true, "Flowdeck_Mutex", out var createdNew);
		if (!createdNew)
		{
			try
			{
				_showEvent = EventWaitHandle.OpenExisting("Flowdeck_ShowEvent");
				_showEvent.Set();
			}
			catch
			{
			}
			Application.Current.Shutdown();
			return;
		}
		_showEvent = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, "Flowdeck_ShowEvent");
		Thread thread = new Thread((ThreadStart)delegate
		{
			while (_showEvent.WaitOne())
			{
				Application.Current.Dispatcher.BeginInvoke((Action)delegate
				{
					if (Application.Current.MainWindow is MainWindow mainWindow)
					{
						mainWindow.RestoreFromCompactMode();
					}
				});
			}
		});
		thread.IsBackground = true;
		thread.Start();
		base.OnStartup(e);
	}

}
