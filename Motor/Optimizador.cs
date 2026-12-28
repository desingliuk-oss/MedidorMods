using System;
using System.Collections;
using System.Reflection;
using Microsoft.Xna.Framework;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ModLoader;

namespace MedidorMods.Motor;

/// <summary>
/// Quita trabajo inútil que se repite en cada fotograma. Ninguna mejora cambia las reglas del juego:
/// todas evitan dibujar cosas que nadie ve o repetir cuentas que dan lo mismo.
/// </summary>
internal static class Optimizador
{
	private const BindingFlags Todo = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	// Los pone Ajustes. Son campos sueltos para poder compararlos uno a uno sin recargar.
	internal static bool DibujosInutiles, CuentasRepetidas, LucesTranquilas, VelocidadNormal, MemoriaLimpia, ZonasListas;

	/// <summary>Trabajo evitado, para enseñarlo en la ventana.</summary>
	internal static long Dibujos, Cuentas, Luces;

	internal static void Poner(Action<string> avisar)
	{
		Probar("Wrath of the Gods", avisar, PonerWrathOfTheGods);
		Probar("Hunt of the Old God", avisar, PonerHuntOfTheOldGod);
		On_TeleportPylonsSystem.IsPlayerNearAPylon += PilonCerca;
		On_Main.GetBestiaryProgressReport += Bestiario;
		On_Lighting.LightTiles += Iluminar;
		On_Main.DoUpdate += Actualizar;
		On_Main.DoDraw += Dibujar;
	}

	internal static void Olvidar()
	{
		DibujosInutiles = CuentasRepetidas = LucesTranquilas = VelocidadNormal = MemoriaLimpia = ZonasListas = false;
		efectosHasta = 0;
		guardado = -1;
		listaDeCopias = null;
		desvanecido = null;
	}

	/// <summary>Si otro mod cambia por dentro, esa mejora se queda sin poner y el juego sigue igual.</summary>
	private static void Probar(string nombre, Action<string> avisar, Action poner)
	{
		try {
			poner();
		}
		catch (Exception e) {
			avisar($"Mejora no disponible ({nombre}): {e.Message}");
		}
	}

	// --- Memoria ------------------------------------------------------------------

	/// <summary>
	/// Cargar muchos mods deja más de 1 GB de huecos que .NET no devuelve solo. Se compacta al entrar en el
	/// mundo, donde la pausa de un par de segundos parece parte de la carga. Si no hay huecos, no hace nada.
	/// </summary>
	internal static void LimpiarMemoria(Action<string> anotar)
	{
		if (!MemoriaLimpia || GC.GetGCMemoryInfo(GCKind.Any).FragmentedBytes < 300L << 20)
			return;
		long antes = GC.GetGCMemoryInfo(GCKind.Any).TotalCommittedBytes;
		var reloj = System.Diagnostics.Stopwatch.StartNew();
		System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
		GC.Collect(2, GCCollectionMode.Aggressive, true, true);
		anotar($"Memoria devuelta: {(antes - GC.GetGCMemoryInfo(GCKind.Any).TotalCommittedBytes) >> 20} MB en {reloj.ElapsedMilliseconds} ms");
	}

	// --- Zonas del mapa -------------------------------------------------------------

	private static Point zona;
	private static int columna;

	/// <summary>Otro mundo tiene otras zonas: una a medias no vale.</summary>
	internal static void OtroMundo() => columna = 0;

	/// <summary>
	/// Terraria encaja los bloques de cada zona de 200x150 la primera vez que se acerca a la pantalla, los 30 000
	/// en un fotograma. Aquí se hace lo mismo con las zonas vecinas, unas columnas por turno, antes de que se vean.
	/// </summary>
	internal static void PrepararZonas()
	{
		var zonas = Main.sectionManager;
		if (!ZonasListas || !zonas.AnyUnfinishedSections)
			return;
		bool Falta(int x, int y) => zonas.SectionLoaded(x, y) && !zonas.SectionFramed(x, y);
		if (columna == 0 || !Falta(zona.X, zona.Y)) {
			columna = 0;
			var aqui = Main.LocalPlayer.Center.ToTileCoordinates();
			int cerca = int.MaxValue;
			for (int x = aqui.X / 200 - 1; x <= aqui.X / 200 + 1; x++)
				for (int y = aqui.Y / 150 - 1; y <= aqui.Y / 150 + 1; y++) {
					int lejos = Math.Abs(x * 200 + 100 - aqui.X) + Math.Abs(y * 150 + 75 - aqui.Y);
					if (lejos < cerca && Falta(x, y))
						(cerca, zona) = (lejos, new Point(x, y));
				}
			if (cerca == int.MaxValue)
				return;
		}
		// Los mismos límites que WorldGen.SectionTileFrame, con un bloque de margen por cada lado.
		WorldGen.GetSectionBounds(zona.X, zona.Y, zona.X, zona.Y, out int x0, out int x1, out int y0, out int y1);
		long inicio = System.Diagnostics.Stopwatch.GetTimestamp();
		bool antes = WorldGen.noMapUpdate;
		WorldGen.noMapUpdate = true;
		try {
			for (int x = x0 - 1 + columna; x < x1 + 1; x++, columna++) {
				if (Ms(System.Diagnostics.Stopwatch.GetTimestamp() - inicio) > 3)
					return;
				for (int y = y0 - 1; y < y1 + 1; y++)
					WorldGen.Reframe(x, y, true);
			}
			zonas.SetSectionFramed(zona.X, zona.Y);
			columna = 0;
		}
		finally {
			WorldGen.noMapUpdate = antes;
		}
	}

	// --- Dibujos inútiles de otros mods ------------------------------------------

	private static uint efectosHasta;
	private static IDictionary listaDeCopias;
	private static FieldInfo desvanecido;

	/// <summary>
	/// Wrath of the Gods dibuja a cada jugador en una imagen por si hay efectos que aplicarle, y si no hay
	/// ninguno la descarta. Solo hace falta cuando alguien acaba de pedir un efecto.
	/// </summary>
	private static void PonerWrathOfTheGods()
	{
		if (Tipo("NoxusBoss", "NoxusBoss.Core.Graphics.Players.PlayerPostProcessingShaderSystem") is not { } t)
			return;
		listaDeCopias = (IDictionary)t.GetField("FinalPlayerTargets", Todo).GetValue(null);
		var pedir = t.GetMethod("ApplyPostProcessingEffect", Todo) ?? throw new MissingMethodException("ApplyPostProcessingEffect");
		MonoModHooks.Modify(pedir, il => new ILCursor(il).EmitDelegate(() => { efectosHasta = Main.GameUpdateCount + 3; }));
		MonoModHooks.Add(t.GetMethod("UpdateTargets", Todo), (Action<Action>)(orig => {
			if (!DibujosInutiles || Main.gameMenu || Main.GameUpdateCount <= efectosHasta) {
				orig();
				return;
			}
			// Se deja apuntado «sin imagen» para cada jugador, igual que hace el mod: hay objetos que lo consultan.
			listaDeCopias.Clear();
			foreach (var p in Main.ActivePlayers)
				listaDeCopias[p.whoAmI] = null;
			Dibujos++;
		}));
	}

	/// <summary>Hunt of the Old God prepara un brillo de bordes que solo se ve en una fase de un jefe.</summary>
	private static void PonerHuntOfTheOldGod()
	{
		if (Tipo("CalamityHunt", "CalamityHunt.Common.Systems.TileEdgeHighlight") is not { } t)
			return;
		desvanecido = t.GetField("_fade", Todo) ?? throw new MissingFieldException("_fade");
		MonoModHooks.Modify(t.GetMethod("CombineTileTargets", Todo), il => {
			var c = new ILCursor(il);
			c.GotoNext(MoveType.After, i => i.MatchCallvirt(out var m) && m.Name == "Invoke");
			var seguir = il.DefineLabel();
			c.Emit(OpCodes.Ldarg_0);
			c.EmitDelegate((object sistema) => {
				if (!DibujosInutiles || (float)desvanecido.GetValue(sistema) > 0.01f)
					return false;
				Dibujos++;
				return true;
			});
			c.Emit(OpCodes.Brfalse, seguir);
			c.Emit(OpCodes.Ret);
			c.MarkLabel(seguir);
		});
	}

	private static Type Tipo(string mod, string nombre) =>
		ModLoader.TryGetMod(mod, out var m) ? m.Code.GetType(nombre) ?? throw new TypeLoadException(nombre) : null;

	// --- Cuentas repetidas --------------------------------------------------------

	private static uint pilonTurno, bestiarioTurno;
	private static bool pilonCerca;
	private static BestiaryUnlockProgressReport bestiario;

	/// <summary>El mapa busca pilones alrededor del jugador en cada fotograma: basta con seis veces por segundo.</summary>
	private static bool PilonCerca(On_TeleportPylonsSystem.orig_IsPlayerNearAPylon orig, Player jugador)
	{
		if (!CuentasRepetidas || jugador.whoAmI != Main.myPlayer)
			return orig(jugador);
		uint turno = Main.GameUpdateCount / 10 + 1;
		if (turno != pilonTurno) {
			pilonTurno = turno;
			pilonCerca = orig(jugador);
		}
		else
			Cuentas++;
		return pilonCerca;
	}

	/// <summary>Hay mods que recuentan el bestiario entero en cada turno: con una vez por segundo sobra.</summary>
	private static BestiaryUnlockProgressReport Bestiario(On_Main.orig_GetBestiaryProgressReport orig)
	{
		if (!CuentasRepetidas || Main.gameMenu)
			return orig();
		uint turno = Main.GameUpdateCount / 60 + 1;
		if (turno != bestiarioTurno) {
			bestiarioTurno = turno;
			bestiario = orig();
		}
		else
			Cuentas++;
		return bestiario;
	}

	// --- Luces --------------------------------------------------------------------

	private static int guardado = -1;

	/// <summary>
	/// Terraria reparte luces, bloques, paredes y agua en un ciclo de 4 fotogramas. Con esta mejora, mientras el
	/// juego no llega a 60 FPS, el ciclo dura 6. Lo que se mueve se sigue dibujando en todos los fotogramas.
	/// </summary>
	private static void Iluminar(On_Lighting.orig_LightTiles orig, int x0, int x1, int y0, int y1)
	{
		if (guardado >= 0) {
			if (Main.renderCount == 99)
				Main.renderCount = guardado;
			guardado = -1;
		}
		else if (LucesTranquilas && Lento && Lighting.UsingNewLighting && Main.renderCount is 1 or 3) {
			guardado = Main.renderCount;
			Main.renderCount = 99; // 99 significa «en este fotograma no toca nada»
			Luces++;
			return;
		}
		orig(x0, x1, y0, y1);
	}

	// --- Velocidad normal ----------------------------------------------------------

	private static double Ms(long marcas) => marcas * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

	/// <summary>Mide cada cuánto se dibuja. Entre turnos no serviría: al omitir dibujos van varios seguidos.</summary>
	private static void Dibujar(On_Main.orig_DoDraw orig, Main self, GameTime tiempo)
	{
		long ahora = System.Diagnostics.Stopwatch.GetTimestamp();
		if (ultimo != 0)
			mediaTotal += (Math.Min(100, Ms(ahora - ultimo)) - mediaTotal) * 0.03;
		ultimo = ahora;
		orig(self, tiempo);
	}

	private static double mediaTurno, mediaTotal = 16;
	private static long ultimo;

	/// <summary>El juego no llega a 60 fotogramas por segundo.</summary>
	internal static bool Lento => mediaTotal > 17.5;

	/// <summary>
	/// Sin omisión de fotogramas, por debajo de 60 FPS la partida entera va a cámara lenta. Mientras pase eso,
	/// se omiten dibujos para que el tiempo del juego corra a su velocidad. El ajuste del jugador no se toca.
	/// </summary>
	private static void Actualizar(On_Main.orig_DoUpdate orig, Main self, ref GameTime tiempo)
	{
		long antes = System.Diagnostics.Stopwatch.GetTimestamp();
		var elegido = Main.FrameSkipMode;
		// Si ni los turnos caben en 60 por segundo, omitir dibujos no ayuda y dejaría la imagen congelada.
		// Al medir se deja como estaba, para que cada fotograma medido tenga un solo turno.
		if (VelocidadNormal && !Medicion.Midiendo && elegido != FrameSkipMode.On && !Main.gameMenu && mediaTurno < 11)
			Main.FrameSkipMode = FrameSkipMode.On;
		try {
			orig(self, ref tiempo);
		}
		finally {
			Main.FrameSkipMode = elegido;
		}
		mediaTurno += (Ms(System.Diagnostics.Stopwatch.GetTimestamp() - antes) - mediaTurno) * 0.03;
	}
}
