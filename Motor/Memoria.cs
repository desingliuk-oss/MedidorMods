using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace MedidorMods.Motor;

public record MemoriaMod(string Mod, string Nombre, long Texturas, int Imagenes, long Sonidos, long Codigo, long Datos)
{
	/// <summary>Las texturas van en la memoria de la gráfica; el resto, en la RAM.</summary>
	public long Ram => Sonidos + Codigo + Datos;
}

/// <summary>Cuánta memoria usa el juego y cuánta ocupan las imágenes de cada mod.</summary>
public class Memoria
{
	public long Juego, Datos, RamTotal, RamUsada, Texturas;
	public List<MemoriaMod> PorMod = new();

	public static Memoria Tomar()
	{
		var gc = GC.GetGCMemoryInfo();
		using var proceso = Process.GetCurrentProcess();
		var m = new Memoria {
			Juego = proceso.PrivateMemorySize64,
			Datos = GC.GetTotalMemory(false),
			RamTotal = gc.TotalAvailableMemoryBytes,
			RamUsada = gc.MemoryLoadBytes,
		};
		var estimada = Estimaciones();
		foreach (var mod in ModLoader.Mods) {
			var (texturas, imagenes) = Contar(mod.Name == "ModLoader" ? Main.Assets as AssetRepository : mod.Assets);
			var e = estimada.GetValueOrDefault(mod.Name);
			m.Texturas += texturas;
			m.PorMod.Add(new MemoriaMod(mod.Name, mod.Name == "ModLoader" ? "Terraria" : mod.DisplayNameClean,
				texturas, imagenes, e.sonidos, e.codigo, e.datos));
		}
		m.PorMod = m.PorMod.OrderByDescending(x => x.Texturas).ToList();
		return m;
	}

	private static (long, int) Contar(AssetRepository almacen)
	{
		long total = 0;
		int cuantas = 0;
		if (almacen == null)
			return (0, 0);
		foreach (var a in almacen.GetLoadedAssets()) {
			if (a is not Asset<Texture2D> { IsLoaded: true } t || t.Value is not { IsDisposed: false } imagen)
				continue;
			long tamano = (long)(imagen.Width * (long)imagen.Height * BytesPorPunto(imagen.Format));
			total += imagen.LevelCount > 1 ? tamano * 4 / 3 : tamano;
			cuantas++;
		}
		return (total, cuantas);
	}

	private static double BytesPorPunto(SurfaceFormat f) => f switch {
		SurfaceFormat.Dxt1 => 0.5,
		SurfaceFormat.Dxt3 or SurfaceFormat.Dxt5 or SurfaceFormat.Alpha8 => 1,
		SurfaceFormat.Bgr565 or SurfaceFormat.Bgra4444 or SurfaceFormat.Bgra5551 or SurfaceFormat.HalfSingle => 2,
		SurfaceFormat.HalfVector4 or SurfaceFormat.Rgba64 or SurfaceFormat.Vector2 => 8,
		SurfaceFormat.Vector4 => 16,
		_ => 4,
	};

	/// <summary>tModLoader calcula estos datos al cargar. Son internos: si cambian, se dejan a cero.</summary>
	private static Dictionary<string, (long sonidos, long codigo, long datos)> Estimaciones()
	{
		const BindingFlags todo = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		var salida = new Dictionary<string, (long, long, long)>();
		var campo = typeof(Main).Assembly.GetType("Terraria.ModLoader.Core.MemoryTracking")?.GetField("modMemoryUsageEstimates", todo);
		if (campo?.GetValue(null) is not IDictionary datos)
			return salida;
		foreach (DictionaryEntry d in datos) {
			long Leer(string nombre) => d.Value.GetType().GetField(nombre, todo)?.GetValue(d.Value) is long v ? Math.Max(0, v) : 0;
			salida[(string)d.Key] = (Leer("sounds"), Leer("code"), Leer("managed"));
		}
		return salida;
	}
}
