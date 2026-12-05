// SPDX-License-Identifier: MIT
// Copyright (c) 2026 David De Prado (Seneca DPJ)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.CompilerServices;
public static class AccessShotVisuals {
 sealed class TileState {public bool Hover;public int Width=-1,Height=-1,Kind=-1,Orientation=-1;}
 static readonly ConditionalWeakTable<Control,TileState> tiles=new();
 static TileState State(Control c)=>tiles.GetValue(c,_=>new());
 public static void TrackHover(Control tile) {
  State(tile);tile.MouseEnter+=(_,_)=>{State(tile).Hover=true;tile.Invalidate();};
  tile.MouseLeave+=(_,_)=>{State(tile).Hover=false;tile.Invalidate();};
 }
 public static GraphicsPath Shape(RectangleF r,int kind) {
  var p=new GraphicsPath();float x=r.X,y=r.Y,w=r.Width,h=r.Height;
  if(kind==1) {
   float tip=Math.Min(24,h*.36f);
   p.AddPolygon(new[]{new PointF(x,y),new PointF(x+w-tip,y),new PointF(x+w,y+h/2),new PointF(x+w-tip,y+h),new PointF(x,y+h)});
  } else {
   float diameter=Math.Min(kind==2?h:26,Math.Min(w,h));
   if(diameter<1){p.AddRectangle(r);return p;}
   p.AddArc(x,y,diameter,diameter,180,90);p.AddArc(x+w-diameter,y,diameter,diameter,270,90);
   p.AddArc(x+w-diameter,y+h-diameter,diameter,diameter,0,90);p.AddArc(x,y+h-diameter,diameter,diameter,90,90);p.CloseFigure();
  }
  return p;
 }
 public static void Paint(Control tile, PaintEventArgs args, object entry, bool dark, bool selected, string? displayTitle = null)
  => Paint(tile, args, entry, dark, selected, displayTitle, null);

 public static void Paint(Control tile,PaintEventArgs args,object entry,bool dark,bool selected,string? displayTitle,Color? selectionTint) {
  if(tile.Width<4 || tile.Height<4)return;
  int kind=StylePolicy.Kind(entry),orientation=((StylePolicy.Get<int>(entry,"Orientation")%360)+360)%360;
  int width=orientation%180==0?tile.Width:tile.Height;
  int height=orientation%180==0?tile.Height:tile.Width;
  UpdateTileRegion(tile,kind,orientation,width,height);
  TileState state=State(tile);
  Graphics g=args.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  using var path=Shape(new RectangleF(1,1,width-3,height-3),kind);
  if(orientation!=0) {
   using var rotate=new Matrix();rotate.RotateAt(orientation,new PointF(width/2f,height/2f));path.Transform(rotate);
   RectangleF b=path.GetBounds();using var normalize=new Matrix();normalize.Translate(-b.X,-b.Y);path.Transform(normalize);
  }
  TileColors colors = selected && selectionTint is Color tint
   ? TintSelection(StylePolicy.Colors(entry, dark, hover: false, selected: false), tint)
   : StylePolicy.Colors(entry, dark, state.Hover, selected);
  using var brush=new SolidBrush(colors.Background);using var pen=new Pen(colors.Border,selected?2.5f:1.2f);
  g.FillPath(brush,path);g.DrawPath(pen,path);
  string title=displayTitle??StylePolicy.Get<string>(entry,"Title");
  float size=Math.Clamp(StylePolicy.Get<int>(entry,"FontSize"),8,48);Font? font=null;
  int tip=kind==1?(int)Math.Min(24,tile.Height*.36f):0;
  var bounds=new RectangleF(10,6,Math.Max(1,tile.Width-20-tip/2),Math.Max(1,tile.Height-12));
  while(true) {
   font?.Dispose();font=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Point);
   var measure=g.MeasureString(title,font,(int)bounds.Width);
   if((measure.Width<=bounds.Width && measure.Height<=bounds.Height)||size<=8)break;size-=1;
  }
  using(font)using(var textBrush=new SolidBrush(colors.Text))using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter})g.DrawString(title,font,textBrush,bounds,format);
 }

 public static void UpdateTileRegion(Control tile,object entry) {
  int orientation=((StylePolicy.Get<int>(entry,"Orientation")%360)+360)%360;
  UpdateTileRegion(tile,StylePolicy.Kind(entry),orientation,orientation%180==0?tile.Width:tile.Height,orientation%180==0?tile.Height:tile.Width);
 }
 static void UpdateTileRegion(Control tile,int kind,int orientation,int width,int height) {
  TileState state=State(tile);
  if(state.Width!=tile.Width || state.Height!=tile.Height || state.Kind!=kind || state.Orientation!=orientation) {
   state.Width=tile.Width;state.Height=tile.Height;state.Kind=kind;state.Orientation=orientation;
   using var regionPath=Shape(new RectangleF(0,0,width,height),kind);
   if(orientation!=0) {
    using var rotate=new Matrix();rotate.RotateAt(orientation,new PointF(width/2f,height/2f));regionPath.Transform(rotate);
    RectangleF b=regionPath.GetBounds();using var normalize=new Matrix();normalize.Translate(-b.X,-b.Y);regionPath.Transform(normalize);
   }
   tile.Region=new Region(regionPath);
  }
 }
 static TileColors TintSelection(TileColors normal, Color tint)
 {
  Color background = Blend(normal.Background, tint, .84);
  Color text = normal.Text;
  if (StylePolicy.Contrast(background, text) < 4.5)
   text = StylePolicy.Contrast(background, Color.White) >= StylePolicy.Contrast(background, Color.Black) ? Color.White : Color.Black;
  return new TileColors(background, text, Blend(tint, Color.White, .35));
 }

 static Color Blend(Color from, Color to, double amount) => Color.FromArgb(
  (int)(from.R + (to.R - from.R) * amount),
  (int)(from.G + (to.G - from.G) * amount),
  (int)(from.B + (to.B - from.B) * amount));

 static void Refresh(object form) {StylePolicy.Invoke(form,"Save");StylePolicy.Invoke(form,"Render");}
 public static void Attach(ContextMenuStrip menu,object form,object entry,Control tile,Func<string,string>? translate=null) {
  Func<string,string> t=translate??(value=>value);
  TrackHover(tile);
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add(t("Color al pasar el ratón…"),null,(_,_)=>{
   var current=StylePolicy.Colors(entry,(bool)StylePolicy.Field(form,"dark"),true,false);
   bool isDark=(bool)StylePolicy.Field(form,"dark");bool isNeo=(bool)StylePolicy.Field(form,"neoMode");
   Color accent=isNeo?Color.FromArgb(49,255,99):isDark?Color.FromArgb(24,52,95):Color.FromArgb(0,120,180);
   using var dialog=new ColorPaletteDialog(current.Background,isDark,isNeo,accent,t("Seleccionar color"),t("Paleta de colores"),t("Color HEX:"),t("Aplicar"),t("Cancelar"));
   if(dialog.ShowDialog((IWin32Window)form)!=DialogResult.OK)return;
   StylePolicy.State(entry).HoverBackground=dialog.SelectedColor.ToArgb();Refresh(form);
  });
  var reset=menu.Items.Add(t("Restablecer color al pasar el ratón"),null,(_,_)=>{StylePolicy.State(entry).HoverBackground=null;Refresh(form);});
  reset.Enabled=StylePolicy.State(entry).HoverBackground.HasValue;
  menu.Items.Add(t("Restaurar colores del tema"),null,(_,_)=>{
   var s=StylePolicy.State(entry);s.ThemeColors=true;s.HoverBackground=null;Refresh(form);
  });
 }
 public static void Load(object form,Func<string,string>? translate=null) {
  Func<string,string> t=translate??(value=>value);
  try {StylePolicy.Load(form);}catch(Exception ex) {MessageBox.Show((IWin32Window)form,string.Format(t("No se pudieron leer los estilos guardados: {0}"),t(ex.Message)),"AccesShot 8.3.1.1",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 }
}

