using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.GameContent.Generation;
using Terraria.ModLoader;
using Terraria.IO;
using Terraria.WorldBuilding;

namespace MedidorMods.Motor;

public record Paso(string Nombre, string Mod, double Segundos);

/// <summary>Cronometra cada paso al crear un mundo. Siempre está activo porque son muy pocos pasos.</summary>
public class CreacionMundo
{
	private static readonly FieldInfo metodo = typeof(PassLegacy).GetField("_method", BindingFlags.Instance | BindingFlags.NonPublic);

	internal static CreacionMundo Ultima;
	private static CreacionMundo actual;
	private static double dentro;

	public DateTime Fecha = DateTime.Now;
	public double Segundos;
	public List<Paso> Pasos = new();

	internal static void Conectar(Action<CreacionMundo> alTerminar)
	{
		On_WorldGenerator.GenerateWorld += (orig, self, progreso) => {
			var previa = actual;
			var esta = actual = new CreacionMundo();
			var reloj = Stopwatch.StartNew();
			try {
				orig(self, progreso);
			}
			finally {
				actual = previa;
			}
			esta.Segundos = reloj.Elapsed.TotalSeconds;
			esta.Pasos = esta.Pasos.OrderByDescending(p => p.Segundos).ToList();
			Ultima = esta;
			alTerminar(esta);
		};
		// GenPass.Apply es tan corto que el juego lo integra dentro de GenerateWorld: hay que cambiar la llamada.
		MonoModHooks.Modify(typeof(WorldGenerator).GetMethod(nameof(WorldGenerator.GenerateWorld)), il => {
			var c = new ILCursor(il);
			while (c.TryGotoNext(i => i.MatchCallvirt<GenPass>(nameof(GenPass.Apply)))) {
				c.Next.OpCode = OpCodes.Call;
				c.Next.Operand = il.Import(typeof(CreacionMundo).GetMethod(nameof(Aplicar)));
			}
		});
	}

	public static void Aplicar(GenPass paso, GenerationProgress progreso, GameConfiguration config)
	{
		double antes = dentro;
		dentro = 0;
		var reloj = Stopwatch.StartNew();
		try {
			paso.Apply(progreso, config);
		}
		finally {
			double total = reloj.Elapsed.TotalSeconds;
			actual?.Pasos.Add(new Paso(paso.Name, Dueno(paso), total - dentro));
			dentro = antes + total;
		}
	}

	internal static void Olvidar()
	{
		Ultima = null;
		actual = null;
	}

	private static string Dueno(GenPass paso)
	{
		var codigo = paso.GetType().Assembly;
		if (paso is PassLegacy && metodo?.GetValue(paso) is Delegate d)
			codigo = d.Method.Module.Assembly;
		return ModLoader.Mods.FirstOrDefault(m => m.Name != "ModLoader" && m.Code == codigo)?.DisplayNameClean;
	}
}
