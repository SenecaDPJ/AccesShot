using System;
using System.Windows.Forms;

namespace AccessShot;

internal static class Program
{
	[STAThread]
	private static void Main(string[] args)
	{
#if STORE_MSIX
#if ACCESS_SHOT_FREEMIUM
		const string dataDirectoryName = "AccessShot-Store-Freemium";
#elif ACCESS_SHOT_PRO
		const string dataDirectoryName = "AccessShot-Store-Pro";
#else
		const string dataDirectoryName = "AccessShot-Store-Free";
#endif
		string defaultDataDirectory = System.IO.Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), dataDirectoryName);
#else
		string defaultDataDirectory = System.IO.Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AccessShot-5.0-Preview");
#endif
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR")))
        {
			Environment.SetEnvironmentVariable("ACCESS_SHOT_DATA_DIR", defaultDataDirectory);
        }

		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(defaultValue: false);
#if ACCESS_SHOT_GITHUB
		if (PortableLaunchMode.ShouldExit(args)) return;
#endif
		using PrimaryDialogPlacement placement = new();
		Application.Run(new MainForm());
	}
}
