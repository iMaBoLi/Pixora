using System;
using System.Linq;
using System.Threading;
using System.Windows;
using Pixora.Core;
using Pixora.UI;

namespace Pixora
{
    public partial class App : Application
    {
        private const string InstanceName = "Pixora.SingleInstance";
        private const string ShowSignal = "Pixora.Show";
        private Mutex mutex;
        private EventWaitHandle signal;

        internal AppController Controller { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            mutex = new Mutex(true, InstanceName, out var first);
            signal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignal);
            if (!first)
            {
                // Opening the app again brings up the running copy.
                signal.Set();
                Shutdown();
                return;
            }

            DispatcherUnhandledException += (s, args) =>
            {
                Log.Error("unhandled", args.Exception);
                args.Handled = true;
                Toast.Show("Something went wrong. Please try again.");
            };

            ThemeManager.Apply();
            Controller = new AppController();
            ThreadPool.RegisterWaitForSingleObject(signal,
                (state, timedOut) => Dispatcher.BeginInvoke(new Action(() => Controller.ShowMain())), null, -1, false);

            var settings = Settings.Current;
            if (!settings.FirstRunDone)
            {
                settings.FirstRunDone = true;
                StartupManager.Set(true);
                settings.Save();
            }
            else if (StartupManager.IsEnabled)
            {
                StartupManager.Set(true); // Keeps the path right if the app was moved.
            }

            if (!e.Args.Contains("--tray")) Controller.ShowMain();
            else NativeMethods.TrimMemory();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Controller?.Dispose();
            signal?.Dispose();
            mutex?.Dispose();
            base.OnExit(e);
        }
    }
}
