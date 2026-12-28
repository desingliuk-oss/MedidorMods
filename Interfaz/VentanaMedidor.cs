using System;
using System.Collections.Generic;
using System.Linq;
using MedidorMods.Motor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader.UI;
using Terraria.UI;

namespace MedidorMods.Interfaz;

/// <summary>Enseña los resultados de una medición.</summary>
public class VentanaMedidor : UIState
{
	private enum Pestana { Resumen, Mods, Memoria, Mundo }

	private static readonly Color Rojo = new(255, 130, 115), Ambar = new(255, 205, 95), Verde = new(140, 225, 150),
		Suave = new(185, 195, 220);

	private readonly Medicion medicion;
	private readonly Dictionary<Pestana, UITextPanel<string>> pestanas = new();
	private UIText nota;
	private UIList lista;

	public VentanaMedidor(Medicion medicion) => this.medicion = medicion;

	private static string T(string clave, params object[] datos) => MedidorMods.Texto(clave, datos);

	public override void OnInitialize()
	{
		var marco = new UIElement { HAlign = 0.5f, Top = { Pixels = 110 } };
		marco.Width.Set(0, 0.85f);
		marco.MaxWidth.Set(960, 0);
		marco.Height.Set(-150, 1);
		Append(marco);

		var panel = new UIPanel { BackgroundColor = UICommon.MainPanelBackground };
		panel.Width.Set(0, 1);
		panel.Height.Set(-55, 1);
		marco.Append(panel);
		marco.Append(new UITextPanel<string>(T("Titulo"), 0.6f, true) {
			HAlign = 0.5f, Top = { Pixels = -38 }, BackgroundColor = UICommon.DefaultUIBlue,
		});

		int i = 0;
		foreach (var p in Enum.GetValues<Pestana>()) {
			var b = Boton(T("Pestana" + p), () => Mostrar(p));
			b.Left.Set(0, 0.25f * i++);
			b.Width.Set(-6, 0.25f);
			b.Top.Set(18, 0);
			b.OnUpdate += _ => b.BorderColor = p == actual ? Ambar : Color.Black;
			pestanas[p] = b;
			panel.Append(b);
		}

		nota = new UIText("", 0.85f) { Top = { Pixels = 64 }, IsWrapped = true, TextOriginX = 0, TextColor = Suave };
		nota.Width.Set(0, 1);
		panel.Append(nota);

		lista = new UIList { ListPadding = 6, ManualSortMethod = _ => { } };
		lista.Width.Set(-26, 1);
		lista.Top.Set(112, 0);
		lista.Height.Set(-116, 1);
		panel.Append(lista);
		var barra = new UIScrollbar { HAlign = 1, Top = { Pixels = 112 } };
		barra.Height.Set(-118, 1);
		barra.SetView(100, 1000);
		lista.SetScrollbar(barra);
		panel.Append(barra);

		var cerrar = Boton(T("Cerrar"), IngameFancyUI.Close);
		var otra = Boton(T("Otra"), () => {
			IngameFancyUI.Close();
			Control.Alternar();
		});
		cerrar.VAlign = otra.VAlign = otra.HAlign = 1;
		cerrar.Width.Set(-4, 0.5f);
		otra.Width.Set(-4, 0.5f);
		marco.Append(cerrar);
		marco.Append(otra);

		Mostrar(Pestana.Resumen);
	}

	private Pestana actual;

	private static UITextPanel<string> Boton(string texto, Action accion)
	{
		var b = new UITextPanel<string>(texto, 0.85f);
		b.Height.Set(34, 0);
		b.PaddingTop = b.PaddingBottom = 8;
		b.PaddingLeft = b.PaddingRight = 4;
		b.WithFadedMouseOver();
		b.OnLeftClick += (_, _) => {
			Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuTick);
			accion();
		};
		return b;
	}

	private void Mostrar(Pestana p)
	{
		actual = p;
		foreach (var (q, b) in pestanas)
			b.TextColor = q == p ? Ambar : Color.White;
		lista.Clear();
		lista.ViewPosition = 0;
		nota.SetText(T("Nota" + p));
		switch (p) {
			case Pestana.Resumen: PonerResumen(); break;
			case Pestana.Mods: PonerMods(); break;
			case Pestana.Memoria: PonerMemoria(); break;
			case Pestana.Mundo: PonerMundo(); break;
		}
		Recalculate();
	}

	private static Color DeTono(Informe.Tono t) => t switch {
		Informe.Tono.Bien => Verde, Informe.Tono.Aviso => Ambar, Informe.Tono.Mal => Rojo, _ => Color.White,
	};

	private void PonerResumen()
	{
		var m = medicion;
		var cifras = new Fila();
		if (m.Fotogramas > 0)
			cifras.Con(T("ResumenFps", (int)Math.Round(m.Fps), (int)Math.Round(m.FpsBajos)), m.Fps >= 57 ? Verde : m.Fps >= 45 ? Ambar : Rojo, 1.1f)
				.Con(T("ResumenTrabajo", Informe.N(m.Trabajo - m.CosteMedidor), Informe.N(m.Juego), Informe.N(m.Dibujo)), Color.White);
		lista.Add(cifras.Con(T("ResumenTiempo", (int)m.Segundos, m.Fotogramas, Informe.N(m.CosteMedidor)), Suave, 0.8f));
		foreach (var (frase, tono) in Informe.Diagnostico(m))
			lista.Add(new Fila().Con(frase, DeTono(tono)));
		lista.Add(new Fila().Con(Informe.Mejoras(m), Verde, 0.8f));

		var peores = m.Mods.Where(g => g.Mod != "ModLoader").Take(5).ToList();
		if (peores.Count > 0) {
			var fila = new Fila().Con(T("Peores"), Ambar);
			foreach (var g in peores)
				fila.Con($"{g.Nombre}: {Informe.N(g.Media)} ms", Color.White);
			lista.Add(fila);
		}
		if (m.Tirones.Count > 0) {
			var fila = new Fila().Con(T("TituloTirones"), Ambar);
			foreach (var t in m.Tirones.Take(6))
				fila.Con(Informe.LineaTiron(t), Suave, 0.8f);
			lista.Add(fila);
		}
		lista.Add(new Fila().Con(T("Guardado", Informe.Carpeta), Suave, 0.75f));
	}

	private void PonerMods()
	{
		var m = medicion;
		double total = Math.Max(0.01, m.Trabajo - m.CosteMedidor);
		lista.Add(new Fila(Informe.Resto(m) / total).Con($"{T("Resto")}: {Informe.N(Informe.Resto(m))} ms", Color.White)
			.Con(string.Join("   ", Informe.PartesDeTerraria(m).Select(p => $"{p.nombre} {Informe.N(p.ms)}")), Suave, 0.8f)
			.Con(T("RestoNota"), Suave, 0.75f));
		foreach (var g in m.Mods.Where(g => g.Mod != "ModLoader" && g.Media >= 0.005)) {
			var fila = new Fila(g.Media / total).Con($"{g.Nombre}: {Informe.N(g.Media)} ms", g.Media >= 1 ? Ambar : Color.White)
				.Con(T("ModFila", Informe.N(g.Maximo), (int)g.Llamadas), Suave, 0.8f);
			var detalle = g.Detalle.Where(d => d.ms >= 0.02).Take(3).ToList();
			if (detalle.Count > 0)
				fila.Con(string.Join("   ", detalle.Select(d => $"{d.punto} {Informe.N(d.ms)}")), Suave, 0.75f);
			lista.Add(fila);
		}
	}

	private void PonerMemoria()
	{
		var x = medicion.Memoria;
		lista.Add(new Fila().Con(T("MemoriaResumen", Informe.Mb(x.Juego), Informe.Mb(x.Datos), Informe.Mb(x.RamUsada), Informe.Mb(x.RamTotal),
			Informe.Mb(x.Texturas)), Color.White));
		foreach (var m in x.PorMod.Where(m => m.Texturas + m.Ram >= 1 << 20))
			lista.Add(new Fila((double)m.Texturas / Math.Max(1, x.Texturas))
				.Con($"{m.Nombre}: {Informe.Mb(m.Texturas)}", m.Texturas >= 200L << 20 ? Ambar : Color.White)
				.Con(T("MemoriaFila", m.Imagenes, Informe.Mb(m.Ram)), Suave, 0.8f));
	}

	private void PonerMundo()
	{
		if (CreacionMundo.Ultima is not { } m) {
			lista.Add(new Fila().Con(T("SinMundo"), Color.White));
			return;
		}
		lista.Add(new Fila().Con(T("MundoResumen", TimeSpan.FromSeconds(m.Segundos).ToString(@"m\:ss"), m.Pasos.Count), Color.White));
		foreach (var p in m.Pasos.Take(60).Where(p => p.Segundos >= 0.05))
			lista.Add(new Fila(p.Segundos / Math.Max(0.1, m.Segundos)).Con($"{p.Nombre}: {Informe.N(p.Segundos)} s", Color.White)
				.Con(p.Mod ?? "Terraria", Suave, 0.8f));
	}
}

/// <summary>Una tarjeta con varios textos que se ajustan al ancho. Puede llevar una barra de fondo.</summary>
public class Fila : UIPanel
{
	private readonly double parte;
	private readonly List<(string texto, Color color, float escala)> partes = new();
	private readonly List<(string texto, Color color, float escala, float y)> lineas = new();
	private float anchoPrevio = -1;

	public Fila(double parte = 0)
	{
		this.parte = Math.Clamp(parte, 0, 1);
		Width.Set(0, 1);
		SetPadding(10);
		BackgroundColor = new Color(33, 43, 79) * 0.8f;
		BorderColor = new Color(60, 75, 125);
	}

	public Fila Con(string texto, Color color, float escala = 0.9f)
	{
		partes.Add((texto, color, escala));
		return this;
	}

	public override void Recalculate()
	{
		base.Recalculate();
		float ancho = GetInnerDimensions().Width;
		if (ancho < 20 || Math.Abs(ancho - anchoPrevio) < 0.5f)
			return;
		anchoPrevio = ancho;
		lineas.Clear();
		float y = 0;
		var fuente = FontAssets.MouseText.Value;
		foreach (var (texto, color, escala) in partes) {
			foreach (string linea in fuente.CreateWrappedText(texto, ancho / escala).Split('\n')) {
				lineas.Add((linea, color, escala, y));
				y += 26 * escala;
			}
			y += 3;
		}
		Height.Set(y + PaddingTop + PaddingBottom, 0);
		base.Recalculate();
	}

	protected override void DrawSelf(SpriteBatch spriteBatch)
	{
		base.DrawSelf(spriteBatch);
		var d = GetInnerDimensions();
		if (parte > 0) {
			var o = GetDimensions();
			spriteBatch.Draw(TextureAssets.MagicPixel.Value,
				new Rectangle((int)o.X + 4, (int)(o.Y + o.Height) - 7, (int)((o.Width - 8) * parte), 3), new Color(255, 205, 95) * 0.8f);
		}
		foreach (var (texto, color, escala, y) in lineas)
			Utils.DrawBorderString(spriteBatch, texto, new Vector2(d.X, d.Y + y), color, escala);
	}
}
