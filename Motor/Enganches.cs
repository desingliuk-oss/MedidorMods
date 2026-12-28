using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace MedidorMods.Motor;

/// <summary>
/// Busca en tModLoader todos los sitios donde se llama a los mods y pone el cronómetro alrededor.
/// Se hace solo la primera vez que se mide, poco a poco, para no congelar el juego.
/// </summary>
internal static class Enganches
{
	private const BindingFlags Todo = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	internal static readonly FieldInfo MetodoDeCapa = typeof(LegacyGameInterfaceLayer).GetField("_drawMethod", Todo);

	// Solo se usan al cargar, guardar o conectarse: no afectan a los FPS.
	private static readonly HashSet<string> Ignorar = new() {
		"SetupContent", "Register", "Load", "Unload", "SetStaticDefaults", "IsLoadingEnabled", "IsCloneable", "NewInstance", "Clone",
		"AutoStaticDefaults", "SaveData", "LoadData", "SaveWorldData", "LoadWorldData", "SaveWorldHeader", "PostSetupContent",
		"AddRecipes", "PostAddRecipes", "AddRecipeGroups", "ResizeArrays", "OnModLoad", "OnModUnload", "NetSend", "NetReceive",
	};

	private static HashSet<string> llamadas;
	private static Queue<(MethodBase metodo, ILContext.Manipulator cambio)> pendientes;
	private static Task<(HashSet<string>, List<int>)> busqueda;
	private static int total;

	/// <summary>Cada modificación puesta, con los puntos que mide, para poder quitarla.</summary>
	private static readonly List<(ILHook gancho, HashSet<int> puntos)> puestos = new();
	private static HashSet<int> puntosDelActual;

	internal static bool Listo { get; private set; }
	internal static int Puestos { get; private set; }
	internal static int Fallidos { get; private set; }
	internal static float Avance => total == 0 || pendientes == null ? 0 : 1 - (float)pendientes.Count / total;

	internal static void Olvidar()
	{
		foreach (var (gancho, _) in puestos)
			gancho.Dispose();
		puestos.Clear();
		Partes.Olvidar();
		llamadas = null;
		pendientes = null;
		busqueda = null;
		Listo = false;
		total = Puestos = Fallidos = 0;
	}

	internal static bool HayPuestos => puestos.Count > 0;

	/// <summary>
	/// Quita los puntos poco a poco. Aunque no se esté midiendo, tenerlos puestos frena el juego.
	/// Devuelve true cuando ya no queda ninguno.
	/// </summary>
	internal static bool Quitar(int milisegundos)
	{
		Listo = false;
		pendientes = null;
		var reloj = System.Diagnostics.Stopwatch.StartNew();
		while (puestos.Count > 0 && reloj.ElapsedMilliseconds < milisegundos) {
			puestos[^1].gancho.Dispose();
			puestos.RemoveAt(puestos.Count - 1);
		}
		if (puestos.Count > 0)
			return false;
		total = Puestos = Fallidos = 0;
		return true;
	}

	/// <summary>Avanza unos milisegundos. Devuelve true cuando ya está todo puesto.</summary>
	internal static bool Avanzar(int milisegundos, Action<string> avisar)
	{
		if (Listo)
			return true;
		if (pendientes == null) {
			busqueda ??= Task.Run(Buscar);
			if (!busqueda.IsCompleted)
				return false;
			var (nombres, codigos) = busqueda.Result;
			llamadas = nombres;
			pendientes = new(codigos.Select(c => (typeof(Main).Module.ResolveMethod(c), (ILContext.Manipulator)Rodear)).Concat(CambiosInternos(avisar)));
			total = pendientes.Count;
			Partes.Poner();
		}
		var reloj = System.Diagnostics.Stopwatch.StartNew();
		while (pendientes.Count > 0 && reloj.ElapsedMilliseconds < milisegundos) {
			var (metodo, cambio) = pendientes.Dequeue();
			try {
				puntosDelActual = new HashSet<int>();
				puestos.Add((new ILHook(metodo, cambio), puntosDelActual));
				Puestos++;
			}
			catch (Exception e) {
				Fallidos++;
				avisar($"No se puede medir {metodo.DeclaringType}.{metodo.Name}: {e.Message}");
			}
		}
		return Listo = pendientes.Count == 0;
	}

	/// <summary>
	/// Hay funciones diminutas que se llaman miles de veces por fotograma, una por bloque. Medirlas
	/// cuesta más que ejecutarlas y falsearía el resultado: se dejan de medir.
	/// </summary>
	internal static int Aligerar(HashSet<int> excesivos)
	{
		var sobran = puestos.Where(p => p.puntos.Overlaps(excesivos)).ToList();
		foreach (var p in sobran) {
			p.gancho.Dispose();
			puestos.Remove(p);
		}
		return sobran.Count;
	}

	// --- Búsqueda --------------------------------------------------------------

	/// <summary>Mira el código del juego que ya está en memoria: no se abre ningún archivo.</summary>
	private static (HashSet<string>, List<int>) Buscar()
	{
		var nombres = new HashSet<string>();
		var metodos = new List<int>();
		foreach (var tipo in typeof(Main).Assembly.GetTypes()) {
			if (tipo.IsGenericTypeDefinition || !Interesa(tipo))
				continue;
			foreach (var m in tipo.GetMethods(Todo | BindingFlags.DeclaredOnly)) {
				if (m.IsGenericMethodDefinition || Ignorar.Contains(m.Name) || m.GetMethodBody()?.GetILAsByteArray() is not { } il)
					continue;
				bool alguna = false;
				foreach (int codigo in LlamadasVirtuales(il)) {
					// Los que empiezan por 6 son métodos del propio juego; los demás, de fuera o genéricos.
					if (codigo >> 24 != 6 || m.Module.ResolveMethod(codigo) is not MethodInfo d || !SeMide(d))
						continue;
					nombres.Add(d.DeclaringType.FullName + "::" + d.Name);
					alguna = true;
				}
				if (alguna)
					metodos.Add(m.MetadataToken);
			}
		}
		return (nombres, metodos);
	}

	private static readonly Dictionary<short, System.Reflection.Emit.OperandType> Datos = typeof(System.Reflection.Emit.OpCodes)
		.GetFields().Select(f => (System.Reflection.Emit.OpCode)f.GetValue(null)).ToDictionary(o => o.Value, o => o.OperandType);

	/// <summary>Recorre las instrucciones de un método y devuelve a qué llama con «callvirt».</summary>
	private static IEnumerable<int> LlamadasVirtuales(byte[] il)
	{
		for (int i = 0; i < il.Length;) {
			short orden = il[i++];
			if (orden == 0xFE)
				orden = (short)(0xFE00 | il[i++]);
			if (orden == System.Reflection.Emit.OpCodes.Callvirt.Value)
				yield return BitConverter.ToInt32(il, i);
			i += Datos[orden] switch {
				System.Reflection.Emit.OperandType.InlineNone => 0,
				System.Reflection.Emit.OperandType.ShortInlineBrTarget or System.Reflection.Emit.OperandType.ShortInlineI
					or System.Reflection.Emit.OperandType.ShortInlineVar => 1,
				System.Reflection.Emit.OperandType.InlineVar => 2,
				System.Reflection.Emit.OperandType.InlineI8 or System.Reflection.Emit.OperandType.InlineR => 8,
				System.Reflection.Emit.OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, i),
				_ => 4,
			};
		}
	}

	/// <summary>Los métodos gigantes de Terraria se dejan en paz: otros mods ya los modifican.</summary>
	private static bool Interesa(Type t)
	{
		while (t.DeclaringType != null)
			t = t.DeclaringType;
		return t.Namespace?.StartsWith("Terraria.ModLoader") == true && !t.Namespace.StartsWith("Terraria.ModLoader.UI")
			|| t.Name is "SkyManager" or "OverlayManager" or "GameInterfaceLayer";
	}

	private static bool SeMide(MethodInfo m)
	{
		if (!m.IsVirtual || m.IsFinal || m.IsSpecialName || m.IsGenericMethodDefinition || Ignorar.Contains(m.Name))
			return false;
		var t = m.DeclaringType;
		if (t.Name is "CustomSky" or "Overlay")
			return m.Name is "Update" or "Draw";
		if (t.Name == "GameInterfaceLayer")
			return m.Name == "DrawSelf";
		if (t.IsNested || t.Namespace?.StartsWith("Terraria.ModLoader") != true || t.IsGenericTypeDefinition)
			return false;
		for (var b = t; b != null; b = b.BaseType)
			if (b.Name is "ModType" or "ModType`1" or "ModType`2")
				return true;
		return false;
	}

	private static string Clave(MethodReference m) => m.DeclaringType.FullName + "::" + m.Name;

	// --- Modificación -------------------------------------------------------------

	private static void Rodear(ILContext il)
	{
		if (llamadas == null)
			return;
		var entrar = typeof(Cronometro).GetMethod(nameof(Cronometro.Entrar));
		var salir = typeof(Cronometro).GetMethod(nameof(Cronometro.Salir));
		foreach (var i in il.Instrs.ToArray()) {
			if (i.OpCode != OpCodes.Callvirt || i.Operand is not MethodReference m || !llamadas.Contains(Clave(m)))
				continue;
			if (i.Previous?.OpCode.OpCodeType == OpCodeType.Prefix || m.Parameters.Any(p => p.ParameterType.ContainsGenericParameter))
				continue;

			// Aparta los datos de la llamada para mirar de qué mod es el objeto, y los devuelve igual.
			var c = new ILCursor(il).Goto(i, MoveType.AfterLabel);
			var apartados = m.Parameters.Select(p => {
				var v = new VariableDefinition(p.ParameterType);
				il.Body.Variables.Add(v);
				return v;
			}).ToArray();
			for (int k = apartados.Length - 1; k >= 0; k--)
				c.Emit(OpCodes.Stloc, apartados[k]);
			c.Emit(OpCodes.Dup);
			c.Emit(OpCodes.Ldc_I4, Punto(m));
			c.Emit(OpCodes.Call, entrar);
			foreach (var v in apartados)
				c.Emit(OpCodes.Ldloc, v);
			c.Goto(i, MoveType.After);
			c.Emit(OpCodes.Call, salir);
		}
	}

	// --- Cambios internos ----------------------------------------------------------

	/// <summary>
	/// Muchos mods sustituyen partes de Terraria. tModLoader apunta cada sustitución y de quién es:
	/// se mide el código del mod y se descuenta el rato en que llama al original.
	/// </summary>
	private static List<(MethodBase, ILContext.Manipulator)> CambiosInternos(Action<string> avisar)
	{
		var salida = new List<(MethodBase, ILContext.Manipulator)>();
		try {
			var listas = (System.Collections.IDictionary)typeof(MonoModHooks).GetField("assemblyDetours", Todo).GetValue(null);
			var vistos = new HashSet<MethodBase>();
			foreach (System.Collections.DictionaryEntry lista in listas) {
				int mod = Cronometro.DeCodigo((Assembly)lista.Key);
				if (mod == 0 || (Assembly)lista.Key == typeof(Enganches).Assembly)
					continue;
				var cambios = (List<DetourInfo>)lista.Value.GetType().GetField("detours", Todo).GetValue(lista.Value);
				foreach (var cambio in cambios.ToArray()) {
					var codigo = cambio.Entry;
					if (codigo == null || codigo.ContainsGenericParameters || codigo.DeclaringType is not { ContainsGenericParameters: false }
						|| codigo.GetMethodBody() == null || !vistos.Add(codigo))
						continue;
					var original = cambio.Method.Method;
					int punto = Punto($"{original.DeclaringType?.Name}.{original.Name} (interno)");
					salida.Add((codigo, il => RodearEntero(il, mod, punto)));
				}
			}
		}
		catch (Exception e) {
			avisar("No se pueden medir los cambios internos: " + e.Message);
		}
		return salida;
	}

	private static void RodearEntero(ILContext il, int mod, int punto)
	{
		var entrar = typeof(Cronometro).GetMethod(nameof(Cronometro.EntrarEn));
		var salir = typeof(Cronometro).GetMethod(nameof(Cronometro.Salir));
		var original = il.Method.Parameters.Select(p => p.ParameterType)
			.FirstOrDefault(t => t.Name.StartsWith("orig_") || t.Name.Contains("Orig") || t.Namespace == "System" && t.Name.StartsWith("Action")
				|| t.Namespace == "System" && t.Name.StartsWith("Func"))?.FullName;
		int terraria = Punto(Partes.Marca + "Otros", false);
		puntosDelActual?.Add(punto);
		foreach (var i in il.Instrs.ToArray()) {
			var c = new ILCursor(il);
			if (i.OpCode == OpCodes.Ret) {
				c.Goto(i, MoveType.AfterLabel);
				c.Emit(OpCodes.Call, salir);
			}
			else if (original != null && i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference { Name: "Invoke" } m
				&& m.DeclaringType.FullName == original && i.Previous?.OpCode.OpCodeType != OpCodeType.Prefix) {
				c.Goto(i, MoveType.AfterLabel);
				c.Emit(OpCodes.Ldc_I4, terraria);
				c.Emit(OpCodes.Call, typeof(Cronometro).GetMethod(nameof(Cronometro.EntrarOriginal)));
				c.Goto(i, MoveType.After);
				c.Emit(OpCodes.Call, salir);
			}
		}
		var principio = new ILCursor(il);
		principio.Emit(OpCodes.Ldc_I4, mod);
		principio.Emit(OpCodes.Ldc_I4, punto);
		principio.Emit(OpCodes.Call, entrar);
	}

	private static int Punto(MethodReference m) => Punto(m.DeclaringType.Name + "." + m.Name);

	internal static int Punto(string nombre, bool apuntar = true)
	{
		int i = Cronometro.Puntos.IndexOf(nombre);
		if (i < 0) {
			i = Cronometro.Puntos.Count;
			Cronometro.Puntos.Add(nombre);
		}
		if (apuntar)
			puntosDelActual?.Add(i);
		return i;
	}
}
