using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace MedidorMods.Motor;

/// <summary>
/// Reparte el tiempo entre los mods. Cada vez que el juego llama a un mod se anota la hora al
/// entrar y al salir. Si un mod provoca que trabaje otro, ese rato se le resta al primero.
/// </summary>
public static class Cronometro
{
	private struct Marco
	{
		public int Mod, Punto;
		public long Inicio, Dentro;
	}

	/// <summary>El puesto 0 es para lo que no se puede atribuir a ningún mod.</summary>
	internal static Mod[] Mods = Array.Empty<Mod>();
	internal static readonly List<string> Puntos = new();

	private static bool activo;
	private static int hilo, altura;
	private static Marco[] pila = new Marco[256];
	private static readonly Dictionary<Type, int> porTipo = new();
	private static readonly Dictionary<string, int> porCapa = new();
	private static readonly Dictionary<Assembly, int> porCodigo = new();
	private static long[] tiempo, veces, fotograma, suma, maximo;

	/// <summary>Lo que tarda el propio medidor en cada llamada, en marcas de reloj.</summary>
	internal static double CostePropio { get; private set; }

	internal static void Preparar()
	{
		Mods = ModLoader.Mods.ToArray(); // el primero es el propio tModLoader
		porTipo.Clear();
		porCapa.Clear();
		porCodigo.Clear();
		for (int i = 1; i < Mods.Length; i++)
			if (Mods[i].Code is Assembly a)
				porCodigo[a] = i;
	}

	internal static void Olvidar()
	{
		activo = false;
		Mods = Array.Empty<Mod>();
		Puntos.Clear();
		porTipo.Clear();
		porCapa.Clear();
		porCodigo.Clear();
		tiempo = veces = fotograma = suma = maximo = null;
	}

	internal static void Empezar()
	{
		hilo = Environment.CurrentManagedThreadId;
		Vaciar();
		activo = true;
		Calibrar();
		Vaciar();
	}

	internal static void Parar()
	{
		activo = false;
		altura = 0;
	}

	private static void Vaciar()
	{
		altura = 0;
		tiempo = new long[Mods.Length * Math.Max(1, Puntos.Count)];
		veces = new long[tiempo.Length];
		fotograma = new long[Mods.Length];
		suma = new long[Mods.Length];
		maximo = new long[Mods.Length];
	}

	private static void Calibrar()
	{
		var objeto = Mods[0].GetContent<ModSystem>().FirstOrDefault() as object ?? Mods[0];
		const int vueltas = 20000;
		for (int i = 0; i < vueltas; i++) { Entrar(objeto, 0); Salir(); }
		long antes = Stopwatch.GetTimestamp();
		for (int i = 0; i < vueltas; i++) { Entrar(objeto, 0); Salir(); }
		CostePropio = (double)(Stopwatch.GetTimestamp() - antes) / vueltas;
	}

	// --- Llamadas que se añaden alrededor de cada mod -------------------------

	public static void Entrar(object quien, int punto)
	{
		if (!activo || Environment.CurrentManagedThreadId != hilo)
			return;
		if (altura == pila.Length)
			Array.Resize(ref pila, altura * 2);
		ref var m = ref pila[altura++];
		m.Mod = quien == null ? 0 : Indice(quien);
		m.Punto = punto;
		m.Dentro = 0;
		m.Inicio = Stopwatch.GetTimestamp();
	}

	/// <summary>Igual, cuando ya se sabe de quién es el código. El 0 es Terraria.</summary>
	public static void EntrarEn(int mod, int punto)
	{
		if (!activo || Environment.CurrentManagedThreadId != hilo)
			return;
		if (altura == pila.Length)
			Array.Resize(ref pila, altura * 2);
		ref var m = ref pila[altura++];
		m.Mod = mod;
		m.Punto = punto;
		m.Dentro = 0;
		m.Inicio = Stopwatch.GetTimestamp();
	}

	/// <summary>Un mod llama al Terraria original: ese rato vuelve a la parte de Terraria en la que estaba.</summary>
	public static void EntrarOriginal(int otros)
	{
		if (!activo || Environment.CurrentManagedThreadId != hilo)
			return;
		int punto = otros;
		for (int i = altura - 1; i >= 0; i--) {
			if (pila[i].Mod == 0) {
				punto = pila[i].Punto;
				break;
			}
		}
		EntrarEn(0, punto);
	}

	public static void Salir()
	{
		if (!activo || altura == 0 || Environment.CurrentManagedThreadId != hilo)
			return;
		long ahora = Stopwatch.GetTimestamp();
		ref var m = ref pila[--altura];
		long total = ahora - m.Inicio, propio = total - m.Dentro;
		int i = m.Mod * Puntos.Count + m.Punto;
		tiempo[i] += propio;
		veces[i]++;
		fotograma[m.Mod] += propio;
		if (altura > 0)
			pila[altura - 1].Dentro += total;
	}

	private static int Indice(object quien)
	{
		var tipo = quien.GetType();
		if (!porTipo.TryGetValue(tipo, out int i)) {
			i = quien is GameInterfaceLayer ? -1 : DeCodigo(tipo.Assembly);
			porTipo[tipo] = i;
		}
		return i >= 0 ? i : DeCapa((GameInterfaceLayer)quien);
	}

	internal static int DeCodigo(Assembly a) => porCodigo.GetValueOrDefault(a);

	/// <summary>Las capas de la pantalla se crean de nuevo en cada fotograma, pero su nombre no cambia.</summary>
	private static int DeCapa(GameInterfaceLayer capa)
	{
		string nombre = capa.Name ?? "";
		if (!porCapa.TryGetValue(nombre, out int i)) {
			i = DeCodigo(capa.GetType().Assembly);
			if (i == 0 && Enganches.MetodoDeCapa?.GetValue(capa as LegacyGameInterfaceLayer) is Delegate d)
				i = DeCodigo(d.Method.Module.Assembly);
			porCapa[nombre] = i;
		}
		return i;
	}

	// --- Fotogramas ----------------------------------------------------------

	/// <summary>Cierra el fotograma y dice qué mod ha tardado más en él.</summary>
	internal static (int mod, long tiempo) CerrarFotograma(bool cuenta)
	{
		altura = 0;
		int peor = 0;
		long delPeor = 0;
		for (int i = 0; i < fotograma.Length; i++) {
			long t = fotograma[i];
			if (cuenta) {
				suma[i] += t;
				if (t > maximo[i])
					maximo[i] = t;
			}
			if (i > 0 && t > delPeor) {
				peor = i;
				delPeor = t;
			}
		}
		Array.Clear(fotograma);
		return (peor, delPeor);
	}

	/// <summary>Puntos que se llaman muchísimo y casi no hacen nada.</summary>
	internal static HashSet<int> Excesivos(int fotogramas)
	{
		var salida = new HashSet<int>();
		int ancho = Puntos.Count;
		for (int p = 0; p < ancho; p++) {
			long v = 0, t = 0;
			for (int i = 0; i < Mods.Length; i++) {
				v += veces[i * ancho + p];
				t += tiempo[i * ancho + p];
			}
			if (v > 400L * fotogramas && t < v * CostePropio * 3 && !Puntos[p].StartsWith(Partes.Marca))
				salida.Add(p);
		}
		return salida;
	}

	/// <summary>Resultado por mod, en milisegundos por fotograma y sin el coste del medidor.</summary>
	internal static List<GastoMod> Resultado(int fotogramas)
	{
		double ms = 1000.0 / Stopwatch.Frequency, n = Math.Max(1, fotogramas);
		var salida = new List<GastoMod>();
		int ancho = Puntos.Count;
		for (int i = 0; i < Mods.Length; i++) {
			long llamadas = 0;
			var detalle = new List<(string, double, double)>();
			for (int p = 0; p < ancho; p++) {
				long v = veces[i * ancho + p];
				if (v == 0)
					continue;
				llamadas += v;
				detalle.Add((Puntos[p], Math.Max(0, tiempo[i * ancho + p] - v * CostePropio / 2) * ms / n, v / n));
			}
			if (llamadas == 0)
				continue;
			salida.Add(new GastoMod(Mods[i].Name, Mods[i].DisplayNameClean,
				Math.Max(0, suma[i] - llamadas * CostePropio / 2) * ms / n, maximo[i] * ms, llamadas / n,
				detalle.OrderByDescending(d => d.Item2).Take(i == 0 ? 40 : 6).ToList()));
		}
		return salida.OrderByDescending(g => g.Media).ToList();
	}
}

public record GastoMod(string Mod, string Nombre, double Media, double Maximo, double Llamadas,
	List<(string punto, double ms, double veces)> Detalle);
