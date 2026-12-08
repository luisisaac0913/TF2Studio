# Plan de Continuación — Errores, Estilo Visual, Animaciones y Exportación Limpia

Este plan ordena las siguientes mejoras de **TF2 Studio** priorizando primero los errores detectados en juego, luego la retroalimentación visual al instalar/exportar, y después los cambios que mayor impacto visual dan al HUD, dejando la exportación ligera como penúltimo paso antes de empaquetar Release.

### Reglas del proyecto (aplican a todas las fases)

* **Arquitectura:** MVVM estricto (cero lógica de negocio en `*.xaml.cs`), lógica de dominio en `TF2Studio.HUD` en C# puro, cero paquetes NuGet nuevos (salvo `Velopack` si se decide en la fase final de Release).
* **UI y codificación:** Paleta estricta **Blanco y Negro** con `{DynamicResource}` y **UTF-8 con BOM** en todos los `.xaml`.
* **Integridad VDF:** Preservación *lossless* de comentarios, `#base`, condicionales (`[$WIN32]`, `if_*`) y `_minmode`.

## Orden de Ejecución

| Orden | Fase / Rama sugerida | Enfoque |
| :--- | :--- | :--- |
| **1** | `fix/pantalla-carga-y-diagnostico` | Corregir `FindAGameButton` visible en pantalla de carga y limpiar falsos avisos `*_360/` |
| **2** | `feat/progreso-instalacion-y-exportacion` | **Barra de progreso visual** en tiempo real durante la instalación y exportación del HUD |
| **3** | `feat/editor-bordes-clientscheme` | **Editor de Bordes** en `ClientScheme.res` + asignación directa en paneles y botones |
| **4** | `feat/animaciones-estado-hud` | **Animaciones dinámicas** (`hudanimations_custom.txt`: vida baja, curación, poca munición, Über 100 %) |
| **5** | `feat/scoreboard-y-retrato-clase` | Personalización avanzada de **Scoreboard (`scoreboard.res`)** y retrato 2D/3D (`cl_hud_playerclass_use_playermodel`) |
| **6** | `feat/exportacion-diferencial-y-zip` | **Penúltimo paso:** exportación diferencial limpia (sin inflar `tf/custom/`) + **Exportar `.zip` compartible** |
| **7** | `chore/release-y-actualizaciones` | *(En espera hasta cerrar QA)* Empaquetado `win-x64`, `IUpdateCheckService` y `README.md` |

## Fase 1 — `fix/pantalla-carga-y-diagnostico` (Errores pendientes primero)

### 1.1 `FindAGameButton` visible en la pantalla de carga

* **Problema:** Al mover el botón de buscar partida (`FindAGameButton` / `TopBar` dentro de `MMDashboard` en `resource/ui/matchmakingdashboard.res`), queda visible flotando encima de la pantalla de carga (`LoadingDialog` / `StatSummary`) dentro de TF2.
* **Solución técnica:**
  1. Comparar `Templates/DefaultTF2/resource/ui/matchmakingdashboard.res` contra HUDs comunitarios funcionales (`jullxhud`, `toonhud`) y revisar cómo `HudScreenParser` / el sincronizador de `FindAGameButton` ajusta `MMDashboard`, `TopBar`, `zpos`, `visible`, `tall` y `loadingdialog.res`.
  2. Ajustar la sincronización para que `FindAGameButton` siga en la posición exacta elegida y sea clickeable en el **Menú principal**, pero **no** quede por encima ni visible durante la pantalla de carga en TF2.
  3. Añadir prueba unitaria verificando el `matchmakingdashboard.res` generado.

### 1.2 Limpieza de falsos avisos `*_360/` en diagnóstico

* En `HudImportDiagnostics.cs`, excluir `resource/ui/build_menu_360/` y `resource/ui/disguise_menu_360/` de las carpetas marcadas como "no estándar", ya que son carpetas oficiales de Valve presentes en `Templates/DefaultTF2/`.

## Fase 2 — `feat/progreso-instalacion-y-exportacion` (Barra de progreso visual)

### Objetivo

Evitar que la interfaz parezca congelada o sin respuesta durante **Instalar en TF2** y **Exportar HUD**, mostrando avance real paso a paso en estilo **Blanco y Negro**.

### Tareas

1. **Reporte de progreso en servicios (`IProgress<HudExportProgress>` en `TF2Studio.HUD`):**
   * Definir `HudExportProgress` (porcentaje `0–100`, paso actual, archivo o fase en curso, ej. *Validando proyecto*, *Copiando .res*, *Procesando materiales y sonidos*, *Instalando en tf/custom*).
   * Emitir reportes reales desde `HudScreenService` / flujo de instalación y exportación sin bloquear el hilo de UI (`async/await` + `Task.Run`).
2. **Barra de progreso visual en UI (`ExportHudWindow.xaml` y `HudWorkspaceView.xaml`):**
   * En `ExportHudWindow` (y al pulsar **Instalar en TF2** desde la barra superior): mostrar una barra de progreso limpia en Blanco y Negro con porcentaje numérico, descripción de la etapa actual y bloqueo seguro de botones para evitar doble clic durante la operación.
   * Al completar, mostrar confirmación breve clara con el resultado o ruta instalada y restablecer el estado normal.
3. **Verificación:**
   * Pruebas unitarias verificando que el reporte de progreso avanza de `0` a `100` en orden correcto y UTF-8 con BOM en los `.xaml` editados.

## Fase 3 — `feat/editor-bordes-clientscheme` (Mayor impacto visual en todo el HUD)

### Objetivo

En TF2, la estética moderna de los HUDs (cajas translúcidas, esquinas redondeadas, sombras y marcos de menú como `MainMenuBGBorder`, `TFFatLineBorder`, `RankBorder`) proviene de la sección **`Borders`** de `resource/clientscheme.res`, no solo de `bgcolor_override`.

### Tareas

1. **Parser y modelo de Bordes (`ClientSchemeService.cs` / `TF2Studio.HUD`):**
   * Leer, editar y crear bloques dentro de `Borders` en `resource/clientscheme.res` de forma *lossless*:
     * Tipo de borde: sólido/esquinas redondeadas (`inset`, `backgroundtype "2"`, `color`, `backgroundcolor` / `fillcolor`) o `image` (9-slice / `ScalableImage`).
     * Parámetros editables: color de fondo, color de línea/borde, grosor (`inset` / `line`), esquinas redondeadas (`bordertype "scalable_image"` o `backgroundtype "2"`), y soporte para duplicar o crear un borde nuevo (ej. `TF2StudioBorder_Custom1`).
2. **Pestaña "Bordes" en `ClientSchemeEditorWindow.xaml`:**
   * Añadir la pestaña **Bordes** junto a **Colores** y **Fuentes** (usando `PillTabControlStyle` y `PaperListBoxItemStyle` en Blanco y Negro).
   * Mostrar lista filtrable de bordes principales (con vista previa en vivo de la caja/borde real sobre fondo oscuro y claro) y formulario visual para ajustar relleno, contorno y estilo sin escribir VDF.
3. **Asignación rápida desde el Inspector y lienzo:**
   * En el inspector derecho y `ElementDetailWindow`, exponer selector de `border` (y `border_default` / `border_armed` en botones) poblado con los bordes reales de `ClientScheme.res` (incluidos los recién creados) y reflejar el borde en el renderizado del lienzo WPF.

## Fase 4 — `feat/animaciones-estado-hud` (Estilo dinámico en partida)

### Objetivo

Permitir configurar visualmente qué pasa cuando cambia el estado del jugador en partida, generando automáticamente `scripts/hudanimations_custom.txt` y registrándolo en `scripts/hudanimations_manifest.txt` (antes de `hudanimations_tf.txt` para no romper las animaciones base de TF2).

### Tareas

1. **Generador *lossless* de animaciones (`HudAnimationsService.cs` en `TF2Studio.HUD`):**
   * Gestionar los 4 eventos clave de TF2 mediante controles visuales simples (color principal, color de alerta/pulso, velocidad `Linear` y toggle de activar/desactivar):
     * **Vida baja (`HudHealthDyingPulse` / `HudHealthDyingPulseStop`):** parpadeo y color de advertencia en los números de salud.
     * **Sobrecuración / Curación de Medic (`HudHealthBonusPulse` / `HudHealthBonusPulseStop`):** pulso de color al recibir curación.
     * **Poca munición (`HudLowAmmoPulse` / `HudLowAmmoPulseStop`):** pulso de color al quedar pocas balas.
     * **ÜberCharge al 100 % (`HudMedicCharged` / `HudMedicChargedStop`):** pulso en barra/porcentaje de carga Medic.
   * Asegurar que `hudanimations_manifest.txt` apunte primero a `scripts/hudanimations_custom.txt` y luego a `scripts/hudanimations_tf.txt`, sin sobrescribir animaciones comunitarias si el usuario abrió un HUD de terceros.
2. **Interfaz visual en `ProjectExtrasWindow` (nueva pestaña *Animaciones*) o diálogo dedicado:**
   * Tarjetas en estilo Blanco y Negro con vista previa animada simple del parpadeo en vivo y botón **Restaurar originales de TF2**.
   * Asegurar que `Instalar en TF2` exporte `scripts/hudanimations_custom.txt` y `scripts/hudanimations_manifest.txt` cuando estén activos.

## Fase 5 — `feat/scoreboard-y-retrato-clase` (Detalles visuales de partida)

### Tareas

1. **Personalización avanzada del Marcador (`resource/ui/scoreboard.res`):**
   * Revisar que `scoreboard.res` permita editar limpiamente colores de encabezados/fondos de equipo **RED** y **BLU**, borde de la tabla (`border`), fuentes de nombres/puntuaciones y visibilidad de estadísticas secundarias (ping, medallas, racha), con vista previa fiel en el lienzo.
2. **Retrato de clase 2D vs. Modelo 3D (`cl_hud_playerclass_use_playermodel`):**
   * Añadir un interruptor claro en **Proyecto → Viewmodels y Visual** (y/o en la pantalla *Clase / Salud*) para alternar entre **Modelo 3D en HUD** (`cl_hud_playerclass_use_playermodel "1"`) y **Retrato 2D clásico** (`"0"`), escribiéndolo automáticamente en `cfg/tf2studio_base.cfg` y reflejándolo en la vista previa.

## Fase 6 — `feat/exportacion-diferencial-y-zip` *(Penúltimo paso antes de Release)*

### Objetivo

Evitar que los HUDs exportados a `tf/custom/` o compartidos con otros jugadores se "inflen" con 300+ archivos idénticos a los de Valve.

### Tareas

1. **Exportación diferencial inteligente (`HudExportDiffService` / `HudScreenService`):**
   * Al ejecutar **Instalar en TF2** (o exportar), comparar cada archivo del proyecto contra `Templates/DefaultTF2/` (normalizando saltos de línea/BOM):
     * Si un `.res` (o carpeta heredada como `build_menu_360/`, `disguise_menu_360/`) **no** tiene cambios frente a la plantilla base, **omitirlo** de la exportación a `tf/custom/` (TF2 lo carga directo desde los `.vpk` oficiales).
     * Incluir únicamente: `info.vdf`, los `.res` modificados, `scripts/hudlayout.res` (si difiere), `resource/clientscheme.res` (si difiere o usa fuentes custom), `scripts/hudanimations_custom.txt` / `hudanimations_manifest.txt` (si hay animaciones activas), `resource/fonts/`, `materials/` activos (fondos/miras/imágenes referenciadas), `sound/` activos y `cfg/` habilitados.
   * Mostrar un resumen breve tras exportar indicando cuántos archivos reales se empaquetaron (ej. `14 archivos modificados exportados; 294 sin cambios omitidos`).
2. **Exportar `.zip` listo para compartir:**
   * Añadir en **Archivo → Exportar HUD como .zip...** (y en `ExportHudWindow`) la generación de un archivo `.zip` limpio con la carpeta raíz del HUD lista para descomprimir en `tf/custom/` (usando `System.IO.Compression.ZipFile` nativo de .NET, cero NuGet nuevos, excluyendo `.tf2studio.json` y archivos temporales del editor).

## Fase 7 — `chore/release-y-actualizaciones` *(En espera hasta cerrar QA completo)*

* Perfil de publicación `win-x64` (`dotnet publish`) verificando `Templates/DefaultTF2/`, `.xaml`, fuentes e íconos.
* Conectar `IUpdateCheckService` (`CheckUpdatesAsync`) con GitHub Releases (evaluando `Velopack` si se desea auto-actualización en un clic).
* Actualizar `README.md` y `docs/screenshots/` con capturas finales del editor en Blanco y Negro.