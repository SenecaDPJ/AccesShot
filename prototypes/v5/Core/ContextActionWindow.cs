using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class ContextActionWindow : Form
{
	private sealed class ActionButton : Button
	{
		internal bool UpgradeLocked { get; set; }

		protected override void OnPaint(PaintEventArgs e)
		{
			if (Enabled && !UpgradeLocked)
			{
				base.OnPaint(e);
				return;
			}

			// Locked dark-theme options must recede into the surface instead of looking highlighted.
			bool darkSurface = BackColor.GetBrightness() < 0.45f;
			Color muted = darkSurface ? Color.FromArgb(133, 145, 159) : Color.FromArgb(112, 121, 131);
			Color surface = UpgradeLocked
				? Blend(BackColor, darkSurface ? Color.Black : Color.FromArgb(78, 86, 95), darkSurface ? 0.48f : 0.32f)
				: BackColor;
			Color text = UpgradeLocked ? muted : darkSurface ? Color.FromArgb(105, 116, 130) : Color.FromArgb(145, 151, 158);
			Color border = UpgradeLocked
				? darkSurface ? Color.FromArgb(48, 57, 68) : Color.FromArgb(165, 173, 182)
				: Blend(surface, muted);
			using SolidBrush fill = new(surface);
			e.Graphics.FillRectangle(fill, ClientRectangle);
			ControlPaint.DrawBorder(e.Graphics, ClientRectangle, border, ButtonBorderStyle.Solid);
			Rectangle textBounds = Rectangle.FromLTRB(Padding.Left + 2, 0, Width - Padding.Right - 2, Height);
			TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, text,
				TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -3, -3));
		}
	}

	private readonly Point anchor;
	private readonly string fontFamily;
	private readonly Color buttonSurface;
	private readonly List<Panel> sections = new();
	private readonly ToolTip actionToolTip = new();
	private Font? actionFont;
	private Font? headingFont;

	public Action? SelectedAction { get; private set; }

	public ContextActionWindow(string title, bool dark, bool neo, Point anchor)
	{
		this.anchor = anchor;
		fontFamily = neo ? NeoTheme.FontName : "Segoe UI";
		Text = title;
		AutoScaleMode = AutoScaleMode.None;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		StartPosition = FormStartPosition.Manual;
		Location = anchor;
		MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
		BackColor = neo ? NeoTheme.Surface : dark ? Color.FromArgb(20, 23, 30) : Color.FromArgb(243, 246, 249);
		ForeColor = neo ? NeoTheme.Ink : dark ? Color.FromArgb(233, 240, 247) : Color.FromArgb(30, 42, 55);
		buttonSurface = neo ? NeoTheme.Surface : dark ? Color.FromArgb(32, 39, 49) : Color.White;
		if (neo) HandleCreated += (_, _) => NeoTheme.ApplyCaption(this, true);
	}

	public void AddSection(string caption, Color accent)
	{
		Panel section = new() { AccessibleName = caption, AccessibleRole = AccessibleRole.Grouping };
		Label heading = new()
		{
			Text = caption,
			BackColor = accent,
			ForeColor = Color.White,
			TextAlign = ContentAlignment.MiddleLeft,
			UseMnemonic = false
		};
		section.Controls.Add(heading);
		Controls.Add(section);
		sections.Add(section);
	}

	public void AddAction(string caption, Action action, bool enabled = true, bool destructive = false,
		bool upgradeLocked = false, string? upgradeHint = null)
	{
		Panel section = sections[^1];
		Color accent = section.Controls[0].BackColor;
		ActionButton button = new()
		{
			Text = caption,
			FlatStyle = FlatStyle.Flat,
			BackColor = buttonSurface,
			ForeColor = ForeColor,
			Enabled = enabled,
			Cursor = enabled ? Cursors.Hand : Cursors.No,
			UseMnemonic = false,
			TextAlign = ContentAlignment.MiddleLeft,
			TabIndex = section.Controls.Count,
			UpgradeLocked = upgradeLocked,
			AccessibleDescription = upgradeLocked ? upgradeHint : null
		};
		button.FlatAppearance.BorderColor = destructive ? Color.FromArgb(201, 67, 76) : accent;
		button.FlatAppearance.MouseOverBackColor = buttonSurface == NeoTheme.Surface
			? Color.FromArgb(30, 42, 53) : Blend(buttonSurface, accent);
		if (upgradeLocked && !string.IsNullOrWhiteSpace(upgradeHint)) actionToolTip.SetToolTip(button, upgradeHint);
		button.Click += (_, _) =>
		{
			if (upgradeLocked)
			{
				action();
				return;
			}
			SelectedAction = action;
			DialogResult = DialogResult.OK;
		};
		section.Controls.Add(button);
	}

	private static Color Blend(Color surface, Color accent) => Color.FromArgb(
		(3 * surface.R + accent.R) / 4, (3 * surface.G + accent.G) / 4, (3 * surface.B + accent.B) / 4);

	private static Color Blend(Color surface, Color overlay, float amount) => Color.FromArgb(
		(int)Math.Round(surface.R + (overlay.R - surface.R) * amount),
		(int)Math.Round(surface.G + (overlay.G - surface.G) * amount),
		(int)Math.Round(surface.B + (overlay.B - surface.B) * amount));

	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		FitToWorkArea((Screen.PrimaryScreen ?? Screen.FromPoint(anchor)).WorkingArea);
	}

	private void FitToWorkArea(Rectangle workArea)
	{
		Size frame = Size - ClientSize;
		int maxWidth = workArea.Width - frame.Width;
		int maxHeight = workArea.Height - frame.Height;
		float scale = DeviceDpi / 96f;

		// Keep the normal text size whenever any column arrangement fits.
		while (scale >= 0.25f)
		{
			SetLayoutFonts(scale);
			int gap = Math.Max(2, (int)Math.Round(10 * scale));
			int preferredWidth = (int)Math.Ceiling(232 * scale);
			int preferredColumns = Math.Clamp((maxWidth - gap) / (int)Math.Ceiling(196 * scale + gap), 1, 3);
			foreach (int columns in new[] { preferredColumns, 3, 2, 1 }.Distinct())
			{
				int width = Math.Min(preferredWidth, (maxWidth - (columns + 1) * gap) / columns);
				if (width < 3 * gap) continue;
				int height = ArrangeSections(columns, width, gap);
				if (height > maxHeight) continue;
				ClientSize = new Size(columns * (width + gap) + gap, height);
				Location = new Point(workArea.Left + (workArea.Width - Width) / 2, workArea.Top + (workArea.Height - Height) / 2);
				return;
			}
			scale *= 0.85f;
		}
		// Unusually small virtual desktops may not fit even the most compact layout.
		ClientSize = new Size(maxWidth, maxHeight);
		Location = workArea.Location;
	}

	private void SetLayoutFonts(float scale)
	{
		Font? oldAction = actionFont;
		Font? oldHeading = headingFont;
		actionFont = new Font(fontFamily, 13 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
		headingFont = new Font(fontFamily, 13 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
		Font = actionFont;
		foreach (Panel section in sections) section.Controls[0].Font = headingFont;
		oldAction?.Dispose();
		oldHeading?.Dispose();
	}

	private int ArrangeSections(int columns, int width, int gap)
	{
		int[] bottoms = new int[columns];
		Array.Fill(bottoms, gap);
		foreach (Panel section in sections)
		{
			int column = Array.IndexOf(bottoms, bottoms.Min());
			int y = 0;
			foreach (Control row in section.Controls)
			{
				bool heading = row is Label;
				int inset = gap;
				row.Padding = new Padding(inset, 0, inset, 0);
				Size textSize = TextRenderer.MeasureText(row.Text, row.Font,
					new Size(width - 2 * inset - 4, int.MaxValue),
					TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
				if (textSize.Width > width - 2 * inset - 4) return int.MaxValue;
				int rowHeight = textSize.Height + (heading ? gap : gap + 4);
				if (y > 0) y += Math.Max(2, gap / 3);
				row.SetBounds(0, y, width, rowHeight);
				y += rowHeight;
			}
			section.SetBounds(gap + column * (width + gap), bottoms[column], width, y);
			section.TabIndex = column * sections.Count + sections.IndexOf(section);
			bottoms[column] += y + gap;
		}
		return bottoms.Max();
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
		DialogResult = DialogResult.Cancel;
		return true;
	}

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (disposing)
		{
			actionFont?.Dispose();
			headingFont?.Dispose();
			actionToolTip.Dispose();
		}
	}
}
