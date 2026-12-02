using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class FoldButton : Button
{
	private readonly Timer orbit = new() { Interval = 50 };
	internal Color OrbitColor { get; set; }
	internal Func<bool>? ActiveInside { get; set; }
	private bool upgradeLocked;
	internal bool UpgradeLocked
	{
		get => upgradeLocked;
		set { if (upgradeLocked == value) return; upgradeLocked = value; Invalidate(); }
	}
	private bool hovering;
	protected override void OnVisibleChanged(EventArgs e)
	{
		base.OnVisibleChanged(e);
		orbit.Enabled = AnimationPolicy.ContinuousEffects && Visible && IsHandleCreated;
	}
	protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); orbit.Enabled = AnimationPolicy.ContinuousEffects && Visible; }
	protected override void OnHandleDestroyed(EventArgs e) { orbit.Stop(); base.OnHandleDestroyed(e); }
	protected override void Dispose(bool disposing) { if (disposing) orbit.Dispose(); base.Dispose(disposing); }
	public FoldButton()
	{
		orbit.Tick += (_, _) => Invalidate();
		Height = 36;
		Margin = Padding.Empty;
		Cursor = Cursors.Hand;
		FlatStyle = FlatStyle.Flat;
		SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
	}
	protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; Invalidate(); }
	protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; Invalidate(); }
	protected override void OnPaint(PaintEventArgs e)
	{
		var g = e.Graphics;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.Clear(BackColor);
		if (AnimationPolicy.ContinuousEffects && ActiveInside?.Invoke() == true)
		{
			double wave = 0.5 - 0.5 * Math.Cos(Environment.TickCount64 * (2 * Math.PI / 3200));
			using var glow = new SolidBrush(Color.FromArgb(18 + (int)(40 * wave), OrbitColor));
			g.FillRectangle(glow, 2, 2, Width - 4, Height - 4);
		}
		int cx = Text.Length <= 1 ? Width / 2 : 20;
		int cy = Height / 2;
		bool highlight = hovering && Text.Length == 1;
		using var halo = new SolidBrush(highlight ? OrbitColor : Color.FromArgb(32, OrbitColor));
		float radius = 12;
		g.FillEllipse(halo, cx - radius, cy - radius, radius * 2, radius * 2);
		if (!AnimationPolicy.ContinuousEffects)
		{
			// Keep the fold control legible without running a time-based effect.
		}
		else if (Text.Length > 1)
		{
			float phase = (float)(Environment.TickCount64 % 2400) / 2400;
			float offset = -8f * (float)Math.Cos(2 * Math.PI * phase);
			using var sweep = new Pen(OrbitColor, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round };
			g.DrawLine(sweep, cx - 15, cy + offset - 3, cx - 15, cy + offset + 3);
		}
		else
		{
		var state = g.Save();
		g.TranslateTransform(cx, cy);
		g.ScaleTransform(.32f, .32f);
		CreationIcon.DrawOrbit(g, OrbitColor, Environment.TickCount64 * 1440 / 8000);
		g.Restore(state);
		}
		using var pen = new Pen(highlight ? Color.Black : OrbitColor, hovering || Focused ? 3.6f : 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
		float arm = 7;
		g.DrawLine(pen, cx - arm, cy, cx + arm, cy);
		if (Text.StartsWith("+")) g.DrawLine(pen, cx, cy - arm, cx, cy + arm);
		if (Text.Length > 2) TextRenderer.DrawText(g, Text.Substring(2), Font, new Rectangle(37,0,Width-40,Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
		if (Text.Length <= 1)
		{
			DrawUpgradeVeil(g);
			return;
		}
		using var frame = new Pen(Color.FromArgb(hovering || Focused ? 255 : 160, ForeColor));
		g.DrawRectangle(frame, 1, 1, Width - 3, Height - 3);
		if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-4,-4), ForeColor, BackColor);
		DrawUpgradeVeil(g);
	}

	private void DrawUpgradeVeil(Graphics graphics)
	{
		if (!UpgradeLocked) return;
		using SolidBrush veil = new(Color.FromArgb(112, 78, 85, 93));
		graphics.FillRectangle(veil, ClientRectangle);
	}
}
