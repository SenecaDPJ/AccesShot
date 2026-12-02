using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AccessShot;

// A UI-thread CBT hook covers managed dialogs as well as native message boxes and file pickers.
internal sealed class PrimaryDialogPlacement : IDisposable
{
	private const int HcbtActivate = 5, HcbtDestroyWnd = 4, WhCbt = 5;
	private readonly HashSet<IntPtr> positioned = new();
	private readonly HookProc callback;
	private readonly IntPtr hook;

	public PrimaryDialogPlacement()
	{
		callback = OnWindowEvent;
		hook = SetWindowsHookEx(WhCbt, callback, IntPtr.Zero, GetCurrentThreadId());
	}

	private IntPtr OnWindowEvent(int code, IntPtr window, IntPtr data)
	{
		if (code == HcbtDestroyWnd) positioned.Remove(window);
		if (code == HcbtActivate && !positioned.Contains(window) && IsDialog(window)
			&& Screen.PrimaryScreen is Screen screen && GetWindowRect(window, out Rect bounds))
		{
			positioned.Add(window);
			Rectangle area = screen.WorkingArea;
			int x = area.Left + Math.Max(0, (area.Width - (bounds.Right - bounds.Left)) / 2);
			int y = area.Top + Math.Max(0, (area.Height - (bounds.Bottom - bounds.Top)) / 2);
			bool shoot = Application.OpenForms.OfType<MainForm>().Any(main => main.TopMost);
			const uint keepSizeAndActivation = 0x0001 | 0x0010;
			SetWindowPos(window, shoot ? new IntPtr(-1) : IntPtr.Zero, x, y, 0, 0,
				shoot ? keepSizeAndActivation : keepSizeAndActivation | 0x0004);
		}
		return CallNextHookEx(hook, code, window, data);
	}

	private static bool IsDialog(IntPtr window)
	{
		if (Control.FromHandle(window) is Form form) return form.Modal;
		StringBuilder name = new(64);
		GetClassName(window, name, name.Capacity);
		return name.ToString() == "#32770";
	}

	public void Dispose()
	{
		if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
	}

	private struct Rect { public int Left, Top, Right, Bottom; }
	private delegate IntPtr HookProc(int code, IntPtr window, IntPtr data);
	[DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
	[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SetWindowsHookEx(int type, HookProc proc, IntPtr module, uint thread);
	[DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
	[DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr window, IntPtr data);
	[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int length);
	[DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
	[DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
