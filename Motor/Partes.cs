using Terraria;
using Terraria.Graphics.Effects;

namespace MedidorMods.Motor;

/// <summary>Separa por partes el trabajo del propio Terraria: luces, bloques, fondos, enemigos…</summary>
internal static class Partes
{
	internal const string Marca = "#";

	private static bool puestas;

	internal static void Olvidar() => puestas = false;

	private static int P(string nombre) => Enganches.Punto(Marca + nombre);

	internal static void Poner()
	{
		if (puestas)
			return;
		puestas = true;
		int luces = P("Luces"), bloques = P("Bloques"), fondos = P("Fondos"), agua = P("Agua"), npcs = P("Npcs"), proyectiles = P("Proyectiles"),
			particulas = P("Particulas"), jugador = P("Jugador"), interfaz = P("Interfaz"), mundo = P("Mundo"), efectos = P("Efectos"),
			sonido = P("Sonido");

		On_Lighting.LightTiles += (o, a, b, c, d) => { Cronometro.EntrarEn(0, luces); o(a, b, c, d); Cronometro.Salir(); };

		On_Main.DrawBlack += (o, s, f) => { Cronometro.EntrarEn(0, bloques); o(s, f); Cronometro.Salir(); };
		On_Main.RenderTiles += (o, s) => { Cronometro.EntrarEn(0, bloques); o(s); Cronometro.Salir(); };
		On_Main.RenderTiles2 += (o, s) => { Cronometro.EntrarEn(0, bloques); o(s); Cronometro.Salir(); };
		On_Main.RenderWalls += (o, s) => { Cronometro.EntrarEn(0, bloques); o(s); Cronometro.Salir(); };
		On_Main.RenderBlack += (o, s) => { Cronometro.EntrarEn(0, bloques); o(s); Cronometro.Salir(); };
		On_Main.DoDraw_WallsAndBlacks += (o, s) => { Cronometro.EntrarEn(0, bloques); o(s); Cronometro.Salir(); };
		On_Main.DoDraw_Tiles_Solid += (o, s) => { Cronometro.EntrarEn(0, bloques); o(s); Cronometro.Salir(); };
		On_Main.DoDraw_Tiles_NonSolid += (o, s) => { Cronometro.EntrarEn(0, bloques); o(s); Cronometro.Salir(); };

		On_Main.DrawBG += (o, s) => { Cronometro.EntrarEn(0, fondos); o(s); Cronometro.Salir(); };
		On_Main.DrawSurfaceBG += (o, s) => { Cronometro.EntrarEn(0, fondos); o(s); Cronometro.Salir(); };
		On_Main.DrawBackground += (o, s) => { Cronometro.EntrarEn(0, fondos); o(s); Cronometro.Salir(); };
		On_Main.RenderBackground += (o, s) => { Cronometro.EntrarEn(0, fondos); o(s); Cronometro.Salir(); };
		On_Main.DrawUnderworldBackground += (o, s, f) => { Cronometro.EntrarEn(0, fondos); o(s, f); Cronometro.Salir(); };
		On_Main.DrawBackgroundBlackFill += (o, s) => { Cronometro.EntrarEn(0, fondos); o(s); Cronometro.Salir(); };

		On_Main.RenderWater += (o, s) => { Cronometro.EntrarEn(0, agua); o(s); Cronometro.Salir(); };
		On_Main.DrawWaters += (o, s, f) => { Cronometro.EntrarEn(0, agua); o(s, f); Cronometro.Salir(); };
		On_Main.DrawLiquid += (o, s, a, b, c, d) => { Cronometro.EntrarEn(0, agua); o(s, a, b, c, d); Cronometro.Salir(); };
		On_Main.DoDraw_Waterfalls += (o, s) => { Cronometro.EntrarEn(0, agua); o(s); Cronometro.Salir(); };
		On_Liquid.UpdateLiquid += o => { Cronometro.EntrarEn(0, agua); o(); Cronometro.Salir(); };

		On_Main.DrawNPCs += (o, s, f) => { Cronometro.EntrarEn(0, npcs); o(s, f); Cronometro.Salir(); };
		On_NPC.UpdateNPC += (o, s, i) => { Cronometro.EntrarEn(0, npcs); o(s, i); Cronometro.Salir(); };
		On_NPC.SpawnNPC += o => { Cronometro.EntrarEn(0, npcs); o(); Cronometro.Salir(); };

		On_Main.DrawProjectiles += (o, s) => { Cronometro.EntrarEn(0, proyectiles); o(s); Cronometro.Salir(); };
		On_Projectile.Update += (o, s, i) => { Cronometro.EntrarEn(0, proyectiles); o(s, i); Cronometro.Salir(); };

		On_Main.DrawDust += (o, s) => { Cronometro.EntrarEn(0, particulas); o(s); Cronometro.Salir(); };
		On_Main.DrawGore += (o, s) => { Cronometro.EntrarEn(0, particulas); o(s); Cronometro.Salir(); };
		On_Main.DrawGoreBehind += (o, s) => { Cronometro.EntrarEn(0, particulas); o(s); Cronometro.Salir(); };
		On_Main.DrawRain += (o, s) => { Cronometro.EntrarEn(0, particulas); o(s); Cronometro.Salir(); };
		On_Dust.UpdateDust += o => { Cronometro.EntrarEn(0, particulas); o(); Cronometro.Salir(); };

		On_Main.DrawPlayers_BehindNPCs += (o, s) => { Cronometro.EntrarEn(0, jugador); o(s); Cronometro.Salir(); };
		On_Main.DrawPlayers_AfterProjectiles += (o, s) => { Cronometro.EntrarEn(0, jugador); o(s); Cronometro.Salir(); };
		On_Player.Update += (o, s, i) => { Cronometro.EntrarEn(0, jugador); o(s, i); Cronometro.Salir(); };

		On_Main.DrawInterface += (o, s, t) => { Cronometro.EntrarEn(0, interfaz); o(s, t); Cronometro.Salir(); };
		On_Main.DrawMap += (o, s, t) => { Cronometro.EntrarEn(0, interfaz); o(s, t); Cronometro.Salir(); };
		On_Main.UpdateUIStates += (o, t) => { Cronometro.EntrarEn(0, interfaz); o(t); Cronometro.Salir(); };

		On_WorldGen.UpdateWorld += o => { Cronometro.EntrarEn(0, mundo); o(); Cronometro.Salir(); };
		On_SceneMetrics.ScanAndExportToMain += (o, s, a) => { Cronometro.EntrarEn(0, mundo); o(s, a); Cronometro.Salir(); };

		On_FilterManager.BeginCapture += (o, s, a, b) => { Cronometro.EntrarEn(0, efectos); o(s, a, b); Cronometro.Salir(); };
		On_FilterManager.EndCapture += (o, s, a, b, c, d) => { Cronometro.EntrarEn(0, efectos); o(s, a, b, c, d); Cronometro.Salir(); };
		On_Main.CheckMonoliths += o => { Cronometro.EntrarEn(0, efectos); o(); Cronometro.Salir(); };
		On_SkyManager.DrawDepthRange += (o, s, a, b, c) => { Cronometro.EntrarEn(0, efectos); o(s, a, b, c); Cronometro.Salir(); };
		On_OverlayManager.Draw += (o, s, a, b, c) => { Cronometro.EntrarEn(0, efectos); o(s, a, b, c); Cronometro.Salir(); };

		On_Main.UpdateAudio += (o, s) => { Cronometro.EntrarEn(0, sonido); o(s); Cronometro.Salir(); };
	}
}
