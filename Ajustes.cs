using System.ComponentModel;
using MedidorMods.Motor;
using Terraria.ModLoader.Config;

namespace MedidorMods;

/// <summary>Las mejoras de rendimiento, para poder apagar la que dé problemas con algún mod.</summary>
public class Ajustes : ModConfig
{
	public override ConfigScope Mode => ConfigScope.ClientSide;

	[DefaultValue(true)] public bool DibujosInutiles;
	[DefaultValue(true)] public bool CuentasRepetidas;
	[DefaultValue(true)] public bool LucesTranquilas;
	[DefaultValue(true)] public bool VelocidadNormal;
	[DefaultValue(true)] public bool MemoriaLimpia;
	[DefaultValue(true)] public bool ZonasListas;

	public override void OnChanged()
	{
		Optimizador.DibujosInutiles = DibujosInutiles;
		Optimizador.CuentasRepetidas = CuentasRepetidas;
		Optimizador.LucesTranquilas = LucesTranquilas;
		Optimizador.VelocidadNormal = VelocidadNormal;
		Optimizador.MemoriaLimpia = MemoriaLimpia;
		Optimizador.ZonasListas = ZonasListas;
	}
}