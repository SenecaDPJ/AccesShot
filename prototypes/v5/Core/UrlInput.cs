using System;
using System.Drawing;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class UrlInput : Panel
{
	private const string HttpPrefix = "http://";
	private const string HttpsPrefix = "https://";
	private readonly TextBox address;
	private readonly Button prefixButton;
	private readonly ContextMenuStrip prefixes;

	public string Address => address.Text;

	public UrlInput(string initialAddress, string addressName, string prefixName, bool neo, Color? neoAccent = null)
	{
		address = new TextBox
		{
			Dock = DockStyle.Fill,
			AutoSize = false,
			AccessibleName = addressName,
			Text = initialAddress
		};
		prefixButton = new Button
		{
			Dock = DockStyle.Right,
			Width = 27,
			Text = "▾",
			AccessibleName = prefixName
		};
		prefixes = new ContextMenuStrip { ShowImageMargin = false };
		prefixes.Items.Add(HttpPrefix, null, (_, _) => ApplyPrefix(HttpPrefix));
		prefixes.Items.Add(HttpsPrefix, null, (_, _) => ApplyPrefix(HttpsPrefix));
		if (neo) NeoTheme.ApplyMenu(prefixes, true, neoAccent);

		prefixButton.Click += (_, _) => ShowPrefixes();
		address.KeyDown += (_, e) =>
		{
			if (!e.Alt || e.KeyCode != Keys.Down) return;
			e.SuppressKeyPress = true;
			ShowPrefixes();
		};
		Controls.Add(address);
		Controls.Add(prefixButton);
	}

	private void ShowPrefixes()
	{
		prefixes.Show(prefixButton, new Point(prefixButton.Width, prefixButton.Height), ToolStripDropDownDirection.BelowLeft);
	}

	private void ApplyPrefix(string prefix)
	{
		string remainder = address.Text.Trim();
		if (remainder.StartsWith(HttpsPrefix, StringComparison.OrdinalIgnoreCase))
			remainder = remainder[HttpsPrefix.Length..];
		else if (remainder.StartsWith(HttpPrefix, StringComparison.OrdinalIgnoreCase))
			remainder = remainder[HttpPrefix.Length..];

		address.Text = prefix + remainder;
		address.Focus();
		address.SelectionStart = address.TextLength;
		address.SelectionLength = 0;
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing) prefixes.Dispose();
		base.Dispose(disposing);
	}
}
