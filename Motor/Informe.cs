using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Terraria;
using Terraria.ModLoader;

namespace MedidorMods.Motor;

/// <summary>Convierte las medidas en frases y las guarda en un archivo de texto en tu PC.</summary>
internal static class Informe
{
	internal enum Tono { Bien, Aviso, Mal, Normal }

	private static string T(string clave, params object[] datos) => MedidorMods.Texto(clave, datos);

	internal static string Carpeta => Path.Combine(Main.SavePath, "MedidorMods");

	internal static string Mb(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.0} GB" : $"{bytes / (double)(1 << 20):0} MB";

	internal static string N(double x) => x >= 10 ? x.ToString("0.0") : x.ToString("0.00");

	/// <summary>Tiempo que no se puede repartir: Terraria y los cambios internos que hacen los mods.</summary>
	internal static double Resto(Medicion m) => Math.Max(0, m.Trabajo - m.Mods.Where(g => g.Mod != "ModLoader").Sum(g => g.Media) - m.CosteMedidor);

	/// <summary>En qué se va ese tiempo: luces, bloques, fondos…</summary>
	internal static List<(string nombre, double ms)> PartesDeTerraria(Medicion m) =>
		m.Mods.Where(g => g.Mod == "ModLoader").SelectMany(g => g.Detalle)
			.Where(d => d.punto.StartsWith(Partes.Marca) && d.punto != Partes.Marca + "Otros" && d.ms >= 0.05)
			.Select(d => (T("Parte" + d.punto[Partes.Marca.Length..]), d.ms)).ToList();

	internal static List<(string, Tono)> Diagnostico(Medicion m)
	{
		var d = new List<(string, Tono)>();
		if (m.Fotogramas < 300)
			d.Add((T("PocosDatos"), Tono.Aviso));
		if (m.Fotogramas == 0)
			return d;
		double trabajo = m.Trabajo - m.CosteMedidor;
		if (m.Fps >= 57 && m.Lentos < m.Fotogramas * 0.01)
			d.Add((T("VaBien"), Tono.Bien));
		if (trabajo > 15)
			d.Add((T("LimiteProcesador", N(trabajo)), Tono.Mal));
		else if (trabajo > 11)
			d.Add((T("CercaProcesador", N(trabajo)), Tono.Aviso));
		else if (m.Fps < 55)
			d.Add((T("LimiteGrafica", N(trabajo)), Tono.Aviso));
		if (m.Lentos >= m.Fotogramas * 0.01) {
			d.Add((T("Tirones", m.Lentos), Tono.Aviso));
			if (m.Tirones.Count(t => t.Limpieza) * 2 >= m.Tirones.Count)
				d.Add((T("TironesLimpieza", N(m.BasuraPorSegundo / (1 << 20))), Tono.Aviso));
		}
		if (m.Memoria.RamTotal > 0 && m.Memoria.RamUsada > m.Memoria.RamTotal * 0.88)
			d.Add((T("RamLlena", (int)(100.0 * m.Memoria.RamUsada / m.Memoria.RamTotal), Mb(m.Memoria.Juego)), Tono.Mal));
		return d;
	}

	internal static string LineaTiron(Tiron t)
	{
		string s = T("TironFila", TimeSpan.FromSeconds(t.Segundo).ToString(@"m\:ss"), N(t.Ms), N(t.Juego), N(t.Dibujo), t.Npcs, t.Proyectiles);
		if (t.Jefe)
			s += " · " + T("ConJefe");
		if (t.Limpieza)
			s += " · " + T("ConLimpieza");
		else if (t.Mod != null && t.MsMod > 2)
			s += " · " + T("TironMod", t.Mod, N(t.MsMod));
		return s;
	}

	internal static string Mejoras(Medicion m) => T("Mejoras", N(m.DibujosMenos), N(m.CuentasMenos), (int)Math.Round(m.LucesMenos * 100));

	internal static string DeMedicion(Medicion m)
	{
		var s = new StringBuilder();
		s.AppendLine($"{T("Titulo")} · {m.Fecha:yyyy-MM-dd HH:mm}").AppendLine();
		s.AppendLine(T("ResumenFps", (int)Math.Round(m.Fps), (int)Math.Round(m.FpsBajos)));
		s.AppendLine(T("ResumenTrabajo", N(m.Trabajo - m.CosteMedidor), N(m.Juego), N(m.Dibujo)));
		s.AppendLine(T("ResumenTiempo", (int)m.Segundos, m.Fotogramas, N(m.CosteMedidor))).AppendLine();
		foreach (var (frase, _) in Diagnostico(m))
			s.AppendLine("- " + frase);
		s.AppendLine("- " + Mejoras(m));
		s.AppendLine().AppendLine("== " + T("PestanaMods"));
		s.AppendLine($"{N(Resto(m)),8} ms  {T("Resto")}");
		foreach (var (parte, ms) in PartesDeTerraria(m))
			s.AppendLine($"              {N(ms)} ms  {parte}");
		foreach (var g in m.Mods.Where(g => g.Mod != "ModLoader")) {
			s.AppendLine($"{N(g.Media),8} ms  {g.Nombre}  ({T("ModFila", N(g.Maximo), (int)g.Llamadas)})");
			foreach (var (punto, ms, veces) in g.Detalle.Where(x => x.Item2 >= 0.01))
				s.AppendLine($"              {N(ms)} ms  {punto}  x{veces:0.#}");
		}
		s.AppendLine().AppendLine("== " + T("TituloTirones"));
		foreach (var t in m.Tirones)
			s.AppendLine(LineaTiron(t));
		s.AppendLine().AppendLine("== " + T("PestanaMemoria"));
		s.AppendLine(T("MemoriaResumen", Mb(m.Memoria.Juego), Mb(m.Memoria.Datos), Mb(m.Memoria.RamUsada), Mb(m.Memoria.RamTotal), Mb(m.Memoria.Texturas)));
		foreach (var x in m.Memoria.PorMod)
			s.AppendLine($"{Mb(x.Texturas),9}  {x.Nombre}  ({T("MemoriaFila", x.Imagenes, Mb(x.Ram))})");
		return s.ToString();
	}

	internal static string DeMundo(CreacionMundo m)
	{
		var s = new StringBuilder();
		s.AppendLine($"{T("Titulo")} · {m.Fecha:yyyy-MM-dd HH:mm}").AppendLine();
		s.AppendLine(T("MundoResumen", TimeSpan.FromSeconds(m.Segundos).ToString(@"m\:ss"), m.Pasos.Count));
		foreach (var p in m.Pasos)
			s.AppendLine($"{N(p.Segundos),8} s  {p.Nombre}  ({p.Mod ?? "Terraria"})");
		return s.ToString();
	}

	internal static void Guardar(Mod mod, string tipo, string texto)
	{
		try {
			Directory.CreateDirectory(Carpeta);
			File.WriteAllText(Path.Combine(Carpeta, $"{tipo} {DateTime.Now:yyyy-MM-dd HH-mm-ss}.txt"), texto);
		}
		catch (Exception e) {
			mod.Logger.Warn("No se pudo guardar el informe", e);
		}
	}
}
