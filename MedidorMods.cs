using System;
using System.Collections.Generic;
using System.Diagnostics;
using MedidorMods.Interfaz;
using MedidorMods.Motor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace MedidorMods;

public class MedidorMods : Mod
{
	internal static ModKeybind Tecla;

	public override void Load()
	{
		Tecla = KeybindLoader.RegisterKeybind(this, "Medir", "None");
		CreacionMundo.Conectar(m => Informe.Guardar(this, "mundo", Informe.DeMundo(m)));
	}

	public override void PostSetupContent()
	{
		Cronometro.Preparar();
		Optimizador.Poner(Logger.Warn);
	}

	public override void Unload()
	{
		Control.Olvidar();
		Cronometro.Olvidar();
		Enganches.Olvidar();
		CreacionMundo.Olvidar();
		Optimizador.Olvidar();
		Tecla = null;
	}

	internal static string Texto(string clave, params object[] datos) =>
		Language.GetTextValue($"Mods.MedidorMods.Ventana.{clave}", datos);
}

/// <summary>Empieza y termina las mediciones. Los cambios se hacen siempre entre dos fotogramas.</summary>
internal static class Control
{
	private enum Estado { Parado, Antes, Preparando, Listo, Probando, Midiendo, Terminando }

	private static Estado estado;
	/// <summary>Fotogramas de prueba antes de medir, para descubrir qué no merece la pena medir.</summary>
	private const int Prueba = 60;

	private static bool conectado;
	private static bool quitando, abriendo;
	/// <summary>Trabajo por fotograma sin medidor, mientras falta compararlo con el de después de ponerlo.</summary>
	private static double? sinMedidor;
	private static MedidorMods Mod => ModContent.GetInstance<MedidorMods>();

	internal static Medicion Ultima { get; private set; }

	internal static void Alternar()
	{
		if (estado == Estado.Midiendo)
			estado = Estado.Terminando;
		else if (estado == Estado.Parado)
			estado = Enganches.Listo && !quitando ? Estado.Listo : Estado.Antes;
	}

	internal static void Cancelar()
	{
		Medicion.Descartar();
		sinMedidor = null;
		estado = Estado.Parado;
	}

	internal static void Olvidar()
	{
		estado = Estado.Parado;
		conectado = quitando = abriendo = false;
		sinMedidor = null;
		Ultima = null;
	}

	internal static void Avanzar()
	{
		if (estado != Estado.Parado && !conectado) {
			On_Main.DoUpdate += AlActualizar;
			On_Main.DoDraw += AlDibujar;
			conectado = true;
		}
		// Al cerrar la ventana de resultados, el juego recupera su velocidad normal.
		if (estado == Estado.Parado && !abriendo && Enganches.HayPuestos && Main.InGameUI.CurrentState is not VentanaMedidor)
			quitando = true;
		if (quitando) {
			if (!Enganches.Quitar(8))
				return;
			quitando = false;
			Mod.Logger.Info("Puntos de medida quitados");
		}
		if (estado == Estado.Antes && !Medicion.Midiendo)
			Medicion.Empezar();
		if (estado != Estado.Preparando || !Enganches.Avanzar(12, Mod.Logger.Warn))
			return;
		Mod.Logger.Info($"Puntos de medida: {Enganches.Puestos}; no disponibles: {Enganches.Fallidos}");
		estado = Estado.Listo;
	}

	private static void AlActualizar(On_Main.orig_DoUpdate orig, Main self, ref GameTime tiempo)
	{
		long antes = Stopwatch.GetTimestamp();
		orig(self, ref tiempo);
		Medicion.Actualizado(Stopwatch.GetTimestamp() - antes);
	}

	private static void AlDibujar(On_Main.orig_DoDraw orig, Main self, GameTime tiempo)
	{
		long antes = Stopwatch.GetTimestamp();
		orig(self, tiempo);
		Medicion.Dibujado(Stopwatch.GetTimestamp() - antes);
		bool bastante = Medicion.FotogramasAhora >= Prueba || Medicion.Llevamos > 5;
		if (estado == Estado.Antes && bastante) {
			sinMedidor = Medicion.TrabajoTipico();
			Medicion.Descartar();
			estado = Estado.Preparando;
		}
		else if (estado == Estado.Listo) {
			Medicion.Empezar();
			estado = Estado.Probando;
		}
		else if (estado == Estado.Probando && bastante) {
			var sobran = Cronometro.Excesivos(System.Math.Max(1, Medicion.FotogramasAhora));
			double conMedidor = Medicion.TrabajoTipico();
			Medicion.Descartar();
			int quitados = Enganches.Aligerar(sobran);
			if (quitados > 0) {
				Mod.Logger.Info($"Puntos que no se miden por ser demasiado frecuentes: {quitados} ({string.Join(", ", System.Linq.Enumerable.Select(sobran, p => Cronometro.Puntos[p]))})");
				estado = Estado.Listo; // otra prueba, por si aún queda alguno
				return;
			}
			if (sinMedidor is { } sin)
				Medicion.Freno = conMedidor - sin;
			sinMedidor = null;
			Medicion.Empezar();
			estado = Estado.Midiendo;
		}
		else if (estado == Estado.Terminando) {
			estado = Estado.Parado;
			Ultima = Medicion.Terminar();
			Informe.Guardar(Mod, "medicion", Informe.DeMedicion(Ultima));
			abriendo = true;
			Main.QueueMainThreadAction(Abrir);
		}
	}

	private static void Abrir()
	{
		abriendo = false;
		if (Ultima != null && !Main.gameMenu)
			IngameFancyUI.OpenUIState(new VentanaMedidor(Ultima));
	}

	/// <summary>Texto pequeño arriba de la pantalla mientras se prepara o se mide.</summary>
	internal static bool DibujarAviso()
	{
		string texto = estado switch {
			Estado.Antes or Estado.Preparando or Estado.Listo or Estado.Probando => MedidorMods.Texto("Preparando", (int)(Enganches.Avance * 100)),
			Estado.Parado when quitando => MedidorMods.Texto("Quitando"),
			Estado.Midiendo => MedidorMods.Texto("Midiendo", TimeSpan.FromSeconds(Medicion.Llevamos).ToString(@"m\:ss"),
				(int)Math.Round(Medicion.FpsAhora), Medicion.TrabajoAhora.ToString("0.0")),
			_ => null,
		};
		if (texto != null)
			Utils.DrawBorderString(Main.spriteBatch, texto, new Vector2(Main.screenWidth / 2f, 6), new Color(255, 205, 95), 0.9f, 0.5f);
		return true;
	}
}

public class SistemaMedidor : ModSystem
{
	public override void UpdateUI(GameTime gameTime) => Control.Avanzar();

	public override void OnWorldLoad() => Optimizador.OtroMundo();

	public override void PostUpdateEverything() => Optimizador.PrepararZonas();

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) =>
		layers.Add(new LegacyGameInterfaceLayer("MedidorMods: Aviso", Control.DibujarAviso, InterfaceScaleType.UI));

	public override void OnWorldUnload() => Main.QueueMainThreadAction(Control.Cancelar);
}

public class JugadorMedidor : ModPlayer
{
	public override void OnEnterWorld() => Optimizador.LimpiarMemoria(Mod.Logger.Info);

	public override void ProcessTriggers(TriggersSet triggersSet)
	{
		if (MedidorMods.Tecla?.JustPressed == true)
			Control.Alternar();
	}
}

public class ComandoMedir : ModCommand
{
	public override string Command => "medir";
	public override CommandType Type => CommandType.Chat;
	public override string Description => MedidorMods.Texto("Comando");
	public override void Action(CommandCaller caller, string input, string[] args) => Control.Alternar();
}

public class ComandoProfile : ComandoMedir
{
	public override string Command => "profile";
}
