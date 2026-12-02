// SPDX-License-Identifier: MIT
// Copyright (c) 2026 David De Prado (Seneca DPJ)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Collections.ObjectModel;
using System.Windows.Forms;

public sealed class ColorPaletteDialog : Form
{
	private static readonly ReadOnlyCollection<Color> reducedPalette = Array.AsReadOnly(new[]
	{
		Color.FromArgb(17, 24, 39), Color.FromArgb(51, 65, 85), Color.FromArgb(100, 116, 139), Color.FromArgb(226, 232, 240),
		Color.FromArgb(30, 58, 138), Color.FromArgb(37, 99, 235), Color.FromArgb(14, 165, 233), Color.FromArgb(13, 148, 136),
		Color.FromArgb(22, 163, 74), Color.FromArgb(132, 204, 22), Color.FromArgb(234, 179, 8), Color.FromArgb(249, 115, 22),
		Color.FromArgb(220, 38, 38), Color.FromArgb(219, 39, 119), Color.FromArgb(147, 51, 234), Color.FromArgb(255, 255, 255)
	});
	public static IReadOnlyList<Color> ReducedPalette => reducedPalette;

	private readonly bool dark;
	private readonly bool neo;
	private readonly bool allowCustomHex;
	private readonly Color accent;
	private readonly FlowLayoutPanel palette;
	private readonly TextBox hexInput;
	private readonly Panel preview;
	private readonly Label validation;
	private readonly Button accept;

	public Color SelectedColor { get; private set; }

	public ColorPaletteDialog(Color initialColor, bool useDarkTheme, bool useNeoTheme, Color accentColor,
		string title, string paletteLabel, string hexLabel, string acceptLabel, string cancelLabel,
		IEnumerable<Color>? paletteColors = null, bool allowCustomHex = true)
	{
		dark = useDarkTheme;
		neo = useNeoTheme;
		this.allowCustomHex = allowCustomHex;
		accent = accentColor;
		SelectedColor = Color.FromArgb(255, initialColor.R, initialColor.G, initialColor.B);
		Color[] availableColors = (paletteColors ?? BuildPalette()).ToArray();
		if (!allowCustomHex && availableColors.Length > 0 && !availableColors.Any(color => color.ToArgb() == SelectedColor.ToArgb()))
		{
			SelectedColor = availableColors
				.OrderBy(color => Math.Pow(color.R - SelectedColor.R, 2) + Math.Pow(color.G - SelectedColor.G, 2) + Math.Pow(color.B - SelectedColor.B, 2))
				.First();
		}

		Text = title;
		ClientSize = allowCustomHex ? new Size(552, 466) : new Size(552, 366);
		StartPosition = FormStartPosition.CenterParent;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowInTaskbar = false;
		Font = new Font(neo ? "Consolas" : "Segoe UI", 9f);

		Color surface = neo ? Color.Black : dark ? Color.FromArgb(25, 30, 38) : Color.FromArgb(244, 247, 250);
		Color panelColor = neo ? Color.Black : dark ? Color.FromArgb(33, 40, 50) : Color.White;
		Color ink = neo ? accent : dark ? Color.FromArgb(235, 240, 246) : Color.FromArgb(35, 48, 63);
		BackColor = surface;
		ForeColor = ink;

		Label heading = new()
		{
			Text = paletteLabel,
			Location = new Point(20, 16),
			Size = new Size(430, 28),
			Font = new Font(Font, FontStyle.Bold),
			ForeColor = ink
		};
		Controls.Add(heading);

		palette = new FlowLayoutPanel
		{
			Location = new Point(18, 52),
			Size = new Size(516, allowCustomHex ? 280 : 230),
			AutoScroll = true,
			WrapContents = true,
			FlowDirection = FlowDirection.LeftToRight,
			BackColor = panelColor,
			Padding = new Padding(5)
		};
		Controls.Add(palette);

		Label hexCaption = new()
		{
			Text = hexLabel,
			Location = new Point(22, 347),
			Size = new Size(95, 28),
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = ink
		};
		if (allowCustomHex) Controls.Add(hexCaption);

		hexInput = new TextBox
		{
			Location = new Point(110, 348),
			Size = new Size(142, 26),
			Text = ToHex(SelectedColor),
			BackColor = panelColor,
			ForeColor = ink,
			BorderStyle = BorderStyle.FixedSingle,
			CharacterCasing = CharacterCasing.Upper
		};
		hexInput.TextChanged += (_, _) => UpdatePreviewFromHex();
		if (allowCustomHex) Controls.Add(hexInput);

		preview = new Panel
		{
			Location = new Point(270, 345),
			Size = new Size(52, 32),
			BackColor = SelectedColor,
			BorderStyle = BorderStyle.FixedSingle
		};
		if (allowCustomHex) Controls.Add(preview);

		validation = new Label
		{
			Location = new Point(334, 348),
			Size = new Size(198, 26),
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = neo ? accent : Color.IndianRed,
			Visible = false
		};
		if (allowCustomHex) Controls.Add(validation);

		int buttonTop = allowCustomHex ? 414 : 314;
		accept = MakeButton(acceptLabel, 340, buttonTop, 92, accent, panelColor, ink);
		accept.Click += (_, _) =>
		{
			if (allowCustomHex)
			{
				if (!TryReadHex(out Color value))
				{
					validation.Text = "#RRGGBB";
					validation.Visible = true;
					hexInput.Focus();
					return;
				}
				SelectedColor = value;
			}
			DialogResult = DialogResult.OK;
			Close();
		};
		Controls.Add(accept);

		Button cancel = MakeButton(cancelLabel, 440, buttonTop, 92, accent, panelColor, ink);
		cancel.DialogResult = DialogResult.Cancel;
		Controls.Add(cancel);
		AcceptButton = accept;
		CancelButton = cancel;

		foreach (Color color in availableColors)
		{
			Button swatch = new()
			{
				Size = new Size(39, 29),
				Margin = new Padding(3),
				BackColor = color,
				FlatStyle = FlatStyle.Flat,
				UseVisualStyleBackColor = false,
				AccessibleName = ToHex(color),
				TabStop = true
			};
			swatch.FlatAppearance.BorderColor = color.ToArgb() == SelectedColor.ToArgb() ? accent : Color.FromArgb(110, 130, 145);
			swatch.FlatAppearance.BorderSize = color.ToArgb() == SelectedColor.ToArgb() ? 2 : 1;
			swatch.FlatAppearance.MouseOverBackColor = color;
			swatch.FlatAppearance.MouseDownBackColor = color;
			swatch.Click += (_, _) => SelectColor(color);
			palette.Controls.Add(swatch);
		}
	}

	private Button MakeButton(string text, int left, int top, int width, Color border, Color fill, Color ink)
	{
		Button button = new()
		{
			Text = text,
			Location = new Point(left, top),
			Size = new Size(width, 34),
			FlatStyle = FlatStyle.Flat,
			BackColor = fill,
			ForeColor = ink
		};
		button.FlatAppearance.BorderColor = border;
		button.FlatAppearance.BorderSize = 1;
		button.FlatAppearance.MouseOverBackColor = neo ? accent : dark ? Color.FromArgb(47, 69, 96) : Color.FromArgb(222, 235, 247);
		button.FlatAppearance.MouseDownBackColor = button.FlatAppearance.MouseOverBackColor;
		return button;
	}

	private void SelectColor(Color color)
	{
		SelectedColor = Color.FromArgb(255, color.R, color.G, color.B);
		hexInput.Text = ToHex(SelectedColor);
		validation.Visible = false;
		foreach (Button swatch in palette.Controls.OfType<Button>())
		{
			bool selected = swatch.BackColor.ToArgb() == SelectedColor.ToArgb();
			swatch.FlatAppearance.BorderColor = selected ? accent : Color.FromArgb(110, 130, 145);
			swatch.FlatAppearance.BorderSize = selected ? 2 : 1;
		}
	}

	private void UpdatePreviewFromHex()
	{
		if (TryReadHex(out Color color))
		{
			SelectedColor = color;
			preview.BackColor = color;
			validation.Visible = false;
			UpdateSwatchSelection(color);
		}
	}

	private void UpdateSwatchSelection(Color color)
	{
		foreach (Button swatch in palette.Controls.OfType<Button>())
		{
			bool selected = swatch.BackColor.ToArgb() == color.ToArgb();
			swatch.FlatAppearance.BorderColor = selected ? accent : Color.FromArgb(110, 130, 145);
			swatch.FlatAppearance.BorderSize = selected ? 2 : 1;
		}
	}

	private bool TryReadHex(out Color color)
	{
		string value = hexInput.Text.Trim();
		if (value.StartsWith('#')) value = value[1..];
		if (value.Length == 6 && uint.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
		{
			color = Color.FromArgb(255, (int)(rgb >> 16), (int)((rgb >> 8) & 0xFF), (int)(rgb & 0xFF));
			return true;
		}
		color = Color.Empty;
		return false;
	}

	private static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

	private static IEnumerable<Color> BuildPalette()
	{
		float[] lightness = { .86f, .72f, .58f, .44f, .30f };
		for (int hue = 0; hue < 360; hue += 30)
			foreach (float light in lightness)
				yield return FromHsl(hue, .76f, light);
		for (int value = 248; value >= 32; value -= 24)
			yield return Color.FromArgb(value, value, value);
	}

	private static Color FromHsl(float hue, float saturation, float lightness)
	{
		float chroma = (1f - Math.Abs(2f * lightness - 1f)) * saturation;
		float segment = hue / 60f;
		float x = chroma * (1f - Math.Abs(segment % 2f - 1f));
		(float r, float g, float b) = segment switch
		{
			< 1 => (chroma, x, 0f),
			< 2 => (x, chroma, 0f),
			< 3 => (0f, chroma, x),
			< 4 => (0f, x, chroma),
			< 5 => (x, 0f, chroma),
			_ => (chroma, 0f, x)
		};
		float match = lightness - chroma / 2f;
		return Color.FromArgb(
			(int)Math.Round((r + match) * 255),
			(int)Math.Round((g + match) * 255),
			(int)Math.Round((b + match) * 255));
	}
}
