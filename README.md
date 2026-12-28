# Optimizador y medidor / Optimizer and Profiler

Mod para tModLoader que hace que el juego vaya mejor con muchos mods y enseña cuáles lo frenan. Autor: Liu.

## Qué mejora

Cada mejora se puede apagar en la configuración del mod.

| Mejora | Qué hace |
|---|---|
| Evitar la cámara lenta | Por debajo de 60 FPS, la partida entera va más lenta. Con esto sigue a su velocidad, a cambio de algún dibujo menos. |
| Saltar dibujos que nadie ve | Wrath of the Gods y Hunt of the Old God redibujan al personaje en cada fotograma para efectos que casi nunca están activos. |
| No repetir cuentas | Recuerda un momento si hay un pilón cerca y cuánto llevas del bestiario. |
| Devolver la memoria que sobra | Al entrar en un mundo, devuelve la que quedó vacía tras cargar los mods: 1,4 GB con 86 mods. Alarga la carga unos 2 segundos. |
| Menos tirones al explorar | Terraria coloca los 30 000 bloques de cada zona nueva en un fotograma. Con esto se preparan poco a poco antes de llegar. |
| Luces más tranquilas | Por debajo de 60 FPS, luces y bloques se refrescan cada 6 fotogramas en vez de cada 4. Solo actúa con la iluminación en Color. |

### Resultados

Medido con 86 mods (Calamity, Thorium, Fargo's Souls, Infernum…), un i5-13420H y 1280x720, alternando las mejoras en la misma escena:

| Escena | Sin mejoras | Con mejoras |
|---|---|---|
| Quieto | 20,9 ms | 16,7 ms |
| Corriendo y atacando | 22,0 ms | 17,6 ms |
| Con enemigos | 22,4 ms | 18,0 ms |
| Moon Lord | 21,6 ms | 17,2 ms |

Es el trabajo del procesador por fotograma: para 60 FPS hacen falta menos de 16,7 ms. La velocidad de la partida pasó de un 85-90 % a un 100 %. Con otros mods u otro PC, las cifras cambian. Buena parte de la ganancia viene de Wrath of the Gods y Hunt of the Old God.

## Capturas

![Resumen](capturas/1-resumen.jpg)

![Tiempo de cada mod](capturas/2-mods.jpg)

## Cómo se mide

1. Dentro de un mundo, escribe `/medir` (o `/profile`). También puedes elegir una tecla en Controles.
2. Juega uno o dos minutos. Lo mejor es medir un combate o el sitio donde notes los bajones.
3. Escribe `/medir` otra vez para ver el resultado: resumen, tiempo de cada mod, memoria y creación del mundo.

Cada medición se guarda como texto en `tModLoader/MedidorMods`, dentro de tus documentos. No se envía nada por internet.

## Límites

- Mide el procesador. El trabajo de la gráfica no se puede repartir por mod.
- Los cambios que un mod hace por dentro de Terraria aparecen en "Terraria y cambios internos".
- La primera medición tarda unos segundos en prepararse. Al cerrar la ventana, el medidor se retira.
- Mientras se mide, el juego puede ir a cámara lenta.
- Solo se ha probado en un jugador.
- No está probado junto a Nitrate ni a High FPS Support, que cambian las mismas partes.

## Compilar

Copia esta carpeta en `ModSources` con el nombre `MedidorMods` y usa **Compilar y recargar**. Hace falta el SDK de .NET 8.

## Compatibilidad

Probado a la vez con 85 mods de otros autores, como Calamity, Thorium, Fargo's Souls e Infernum. La [lista completa con versiones](COMPATIBILIDAD.md) indica también qué falta por probar.

## Licencia

Puedes usarlo gratis, incluirlo en colecciones y aprender del código. No puedes volver a subirlo, venderlo ni presentarlo como tuyo. Si reutilizas una parte, da crédito a **Liu** y enlaza aquí. Los detalles están en [LICENSE.md](LICENSE.md).

## English

Makes tModLoader run better with many mods and shows which ones slow it down. With 86 mods, processor work per frame dropped by about 20 %, and the game kept its normal speed instead of slow motion below 60 FPS. Each fix can be turned off in the mod config. To measure, type `/profile` inside a world, play for a minute or two and type `/profile` again. Nothing is sent online.

Free to use, but do not re-upload, sell or claim it as yours. Credit **Liu** if you reuse code. See [LICENSE.md](LICENSE.md).
