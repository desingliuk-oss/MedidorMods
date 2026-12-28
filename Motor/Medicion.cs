using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Terraria;

namespace MedidorMods.Motor;

/// <summary>Un tirón: un fotograma mucho más lento que los demás.</summary>
public record Tiron(double Segundo, double Ms, double Juego, double Dibujo, bool Limpieza, string Mod, double MsMod,
	int Npcs, int Proyectiles, bool Jefe);

/// <summary>Los datos de una medición, desde que se empieza hasta que se para.</summary>
public class Medicion
{
	private const int MaximoTirones = 12;

	public DateTime Fecha = DateTime.Now;
	public double Segundos, Fps, FpsBajos, Trabajo, Juego, Dibujo, Limpieza, BasuraPorSegundo, CosteMedidor;
	public int Fotogramas, Limpiezas, Lentos;
	public List<GastoMod> Mods = new();
	public List<Tiron> Tirones = new();
	public Memoria Memoria;
	/// <summary>Trabajo evitado por las mejoras, por fotograma.</summary>
	public double DibujosMenos, CuentasMenos, LucesMenos;

	// --- En marcha -----------------------------------------------------------

	private static Medicion actual;
	private static long inicio, ultimoDibujo, actualizar, dibujar;
	private static TimeSpan pausaInicial, pausaPrevia;
	private static long basuraInicial, dibujosIniciales, cuentasIniciales, lucesIniciales;
	private static int limpiezasInicial;
	private readonly List<float> intervalos = new();
	private readonly List<double> trabajos = new();
	private double sumaJuego, sumaDibujo;

	/// <summary>
	/// Lo que frena el medidor: trabajo por fotograma con el cronómetro puesto menos sin él. Solo vale si las dos
	/// medidas se toman seguidas, en la misma escena, así que no se recalcula al medir otra vez.
	/// </summary>
	internal static double Freno;

	internal static bool Midiendo => actual != null;
	internal static double Llevamos => Midiendo ? Ms(Stopwatch.GetTimestamp() - inicio) / 1000 : 0;
	internal static double FpsAhora { get; private set; }
	internal static double TrabajoAhora { get; private set; }

	/// <summary>Con la ventana en segundo plano el juego va más lento a propósito: esos fotogramas no cuentan.</summary>
	internal static bool ContarSinFoco = false;

	private static double Ms(long marcas) => marcas * 1000.0 / Stopwatch.Frequency;

	internal static void Empezar()
	{
		Cronometro.Empezar();
		pausaInicial = pausaPrevia = GC.GetTotalPauseDuration();
		basuraInicial = GC.GetTotalAllocatedBytes();
		limpiezasInicial = GC.CollectionCount(2);
		(dibujosIniciales, cuentasIniciales, lucesIniciales) = (Optimizador.Dibujos, Optimizador.Cuentas, Optimizador.Luces);
		actualizar = dibujar = ultimoDibujo = 0;
		FpsAhora = 60;
		inicio = Stopwatch.GetTimestamp();
		actual = new Medicion();
	}

	internal static int FotogramasAhora => actual?.intervalos.Count ?? 0;

	/// <summary>El fotograma del medio: no le afectan los tirones sueltos.</summary>
	internal static double TrabajoTipico() => actual is not { trabajos.Count: > 0 } m ? 0 : m.trabajos.OrderBy(x => x).ElementAt(m.trabajos.Count / 2);

	internal static void Descartar()
	{
		actual = null;
		Cronometro.Parar();
	}

	internal static Medicion Terminar()
	{
		var m = actual;
		actual = null;
		if (m == null)
			return null;
		m.Segundos = Ms(Stopwatch.GetTimestamp() - inicio) / 1000;
		m.Limpieza = (GC.GetTotalPauseDuration() - pausaInicial).TotalMilliseconds;
		m.Limpiezas = GC.CollectionCount(2) - limpiezasInicial;
		m.BasuraPorSegundo = (GC.GetTotalAllocatedBytes() - basuraInicial) / Math.Max(1, m.Segundos);
		m.Fotogramas = m.intervalos.Count;
		if (m.Fotogramas > 0) {
			var orden = m.intervalos.OrderByDescending(x => x).ToList();
			m.Fps = 1000.0 / m.intervalos.Average();
			m.FpsBajos = 1000.0 / orden.Take(Math.Max(1, orden.Count / 100)).Average();
			m.Lentos = orden.Count(x => x > 25);
			m.Juego = m.sumaJuego / m.Fotogramas;
			m.Dibujo = m.sumaDibujo / m.Fotogramas;
			m.Trabajo = m.Juego + m.Dibujo;
			m.DibujosMenos = (double)(Optimizador.Dibujos - dibujosIniciales) / m.Fotogramas;
			m.CuentasMenos = (double)(Optimizador.Cuentas - cuentasIniciales) / m.Fotogramas;
			m.LucesMenos = (double)(Optimizador.Luces - lucesIniciales) / m.Fotogramas;
		}
		m.Mods = Cronometro.Resultado(m.Fotogramas);
		double calculado = m.Mods.Sum(g => g.Llamadas) * Ms(1) * Cronometro.CostePropio;
		m.CosteMedidor = Math.Clamp(Freno, calculado, Math.Max(calculado, m.Trabajo * 0.35));
		m.Tirones = m.Tirones.OrderByDescending(t => t.Ms).ToList();
		m.Memoria = Memoria.Tomar();
		Cronometro.Parar();
		return m;
	}

	internal static void Actualizado(long marcas) => actualizar += marcas;

	internal static void Dibujado(long marcas)
	{
		if (actual == null)
			return;
		dibujar += marcas;
		long ahora = Stopwatch.GetTimestamp();
		var pausa = GC.GetTotalPauseDuration();
		bool cuenta = ultimoDibujo != 0 && (Main.hasFocus || ContarSinFoco);
		var (mod, tiempoMod) = Cronometro.CerrarFotograma(cuenta);
		if (cuenta)
			actual.Anotar(Ms(ahora - ultimoDibujo), Ms(actualizar), Ms(dibujar), (pausa - pausaPrevia).TotalMilliseconds, mod, Ms(tiempoMod));
		ultimoDibujo = ahora;
		pausaPrevia = pausa;
		actualizar = dibujar = 0;
	}

	private void Anotar(double intervalo, double juego, double dibujo, double pausa, int mod, double msMod)
	{
		intervalos.Add((float)intervalo);
		sumaJuego += juego;
		sumaDibujo += dibujo;
		trabajos.Add(juego + dibujo);
		FpsAhora += (1000 / Math.Max(0.1, intervalo) - FpsAhora) * 0.05;
		TrabajoAhora += (juego + dibujo - TrabajoAhora) * 0.05;
		if (intervalo < 25 || Tirones.Count >= MaximoTirones && intervalo <= Tirones.Min(t => t.Ms))
			return;
		if (Tirones.Count >= MaximoTirones)
			Tirones.Remove(Tirones.MinBy(t => t.Ms));
		int npcs = 0, proyectiles = 0;
		bool jefe = false;
		foreach (var n in Main.ActiveNPCs) {
			npcs++;
			jefe |= n.boss;
		}
		foreach (var _ in Main.ActiveProjectiles)
			proyectiles++;
		Tirones.Add(new Tiron(Llevamos, intervalo, juego, dibujo, pausa > intervalo * 0.3,
			mod == 0 ? null : Cronometro.Mods[mod].DisplayNameClean, msMod, npcs, proyectiles, jefe));
	}
}
