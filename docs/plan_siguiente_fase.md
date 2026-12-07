# Plan Maestro de Evolución — TF2 Studio (Fases 25–29)

Este documento define la hoja de ruta ordenada para la siguiente etapa de **TF2 Studio**, manteniendo sin excepciones las reglas del proyecto:

- **Arquitectura:** MVVM estricto (cero lógica de negocio en `*.xaml.cs`), pure C# en `TF2Studio.HUD`, sin paquetes NuGet nuevos.
- **Estilo y recursos:** Paleta **Blanco y Negro** con paneles flotantes (`{DynamicResource}`), **UTF-8 con BOM** obligatorio en todo `.xaml`.
- **Integridad VDF:** Edición *lossless* sobre `.res`, `scripts/hudlayout.res` y `ClientScheme.res` clonados de `Templates/DefaultTF2/`, preservando comentarios, condicionales (`[$WIN32]`, `if_*`) y bloques existentes.
- **Control de versiones:** Una rama dedicada por fase desde `main` (tras fusionar `feat/ui-papel-flotante`), compilación limpia (`0` errores, `0` advertencias), pruebas unitarias en verde y actualización de `PROGRESS.md` al cerrar cada rama.

---

## Orden de Ejecución

| Orden | Rama | Objetivo principal | Prioridad |
| :--- | :--- | :--- | :--- |
| **1** | `feat/inspector-inteligente-y-botones` | Clasificación real de `ControlName`, botones personalizables de verdad y edición de hijos en paneles compuestos | **Crítica (Obligatoria primero)** |
| **2** | `feat/anclajes-multiresolucion-y-ux` | Anclajes relativos automáticos (`c-`, `r`, `f0`, `pin_to_sibling`) para `16:9 / 16:10 / 4:3`, atajos `Ctrl+C/V/D`, búsqueda rápida y *Ajustes globales* | **Alta** |
| **3** | `feat/qa-tf2-e-importacion-huds` | QA real en partida dentro de TF2 e importación tolerante de HUDs de la comunidad (ToonHUD, budhud, etc.) | **Alta** |
| **4** | `feat/expansion-y-cierre-alcance` | Pantallas faltantes (`spectator.res`, `hudmannvsmachinestatus.res`), decisión sobre *Chat IA* y flujo guiado 3D (`studiomdl.exe`) | **Media (Opcional)** |
| **5** | `chore/release-y-actualizaciones` | Perfil `dotnet publish` (`win-x64`), empaquetado de plantillas/recursos y conexión de `IUpdateCheckService` a GitHub Releases | **Final (Solo al cerrar pruebas `F5`)** |

---

## Fase 1 (Prioridad 1) — `feat/inspector-inteligente-y-botones`

### Problema que resuelve
1. Hoy el inspector derecho y *Editar en detalle...* muestran exactamente las mismas propiedades genéricas (`Color de fondo`, `Color de fuente`, `Tipo de fuente`, `Texto`, `Imagen`) sin importar qué `ControlName` tenga el elemento.
2. Botones reales de TF2 (`CExImageButton`, `CExButton`) ignoran `bgcolor_override` / `fgcolor_override` porque usan propiedades por estado (`defaultBgColor_override`, `armedBgColor_override`, `depressedBgColor_override`, `image_drawcolor`, `border_default`, etc.).
3. Contenedores compuestos (`EditablePanel` como `Notifications_ShowButtonPanel`, `RankPanel`, `FriendsContainer`) no dibujan nada por sí mismos: lo visible está en **subelementos hijos** (`SubButton`, `SubImage`, `Notifications_CountLabel`, `RankBorder`, etc.) que actualmente no son editables desde el botón seleccionado.

### 1.1 Clasificación de elementos (`HudControlCapability` / `HudElementKind`)
Crear una taxonomía explícita en `TF2Studio.HUD` a partir de `ControlName` (y atributos presentes en el bloque VDF) para determinar **qué capacidades soporta realmente cada elemento**:

| Categoría | `ControlName` típicos | Propiedades que SÍ aplican | Propiedades que se OCULTAN / desactivan |
| :--- | :--- | :--- | :--- |
| **Contenedor compuesto** | `EditablePanel`, `Panel`, `CTFClientScoreBoardDialog`, `Notifications_ShowButtonPanel`, `RankPanel` | `xpos`, `ypos`, `wide`, `tall`, `zpos`, `visible`, `enabled`, `bgcolor_override` (solo si `PaintBackgroundType` o `bgcolor_override` aplica), `border`, **Lista de hijos editables** | `labelText`, `font`, `fgcolor_override`, `image` |
| **Botón de texto** | `CExButton`, `Button` | Geometría, `labelText`, `font`, `textAlignment`, `defaultBgColor_override`, `armedBgColor_override`, `depressedBgColor_override`, `defaultFgColor_override`, `armedFgColor_override`, `border_default`, `border_armed`, `command`, `sound_depressed`, `sound_armed` | `image`, `scaleImage`, `image_drawcolor` |
| **Botón con imagen / ícono** | `CExImageButton`, `ImageButton`, `CTFImageButton` | Geometría, `labelText` (si tiene texto), `font`, estados `default/armed/depressed` (Bg y Fg), `border_default`, `border_armed`, **SubImage** (`image`, `scaleImage`, `drawColor` / `image_drawcolor`, `image_armedcolor`), `command` | Campos redundantes si no usa texto |
| **Etiqueta de texto** | `CExLabel`, `Label`, `CTFLabel` | Geometría, `labelText`, `font`, `fgcolor_override`, `bgcolor_override`, `textAlignment`, `allcaps`, `wrap`, `centerwrap` | `image`, estados de botón (`armed*`), `command` |
| **Imagen / Ícono** | `ImagePanel`, `CTFImagePanel`, `ScalableImagePanel` | Geometría, `image`, `scaleImage`, `drawColor` / `fillcolor`, `alpha`, `border` | `labelText`, `font`, `fgcolor_override`, estados de botón |
| **Barra / Medidor** | `ContinuousProgressBar`, `ScalableImagePanel` (barras), `EditablePanel` de carga | Geometría, `fgcolor_override`, `bgcolor_override`, `border`, `visible`, `alpha` | `labelText`, `font`, `image` (salvo que use textura) |
| **Campo / Lista / Decorativo** | `TextEntry`, `SectionedListPanel`, `ImagePanel` de borde | Geometría, `fgcolor_override`, `bgcolor_override`, `font` (si texto), `border` | Propiedades incompatibles según el control |

### 1.2 Botones personalizables de verdad (VDF + Vista Previa)
1. **Lectura y escritura lossless de estados en `CExButton` / `CExImageButton`:**
   - Soportar `defaultBgColor_override`, `armedBgColor_override`, `depressedBgColor_override`.
   - Soportar `defaultFgColor_override`, `armedFgColor_override`, `depressedFgColor_override`.
   - Soportar `image_drawcolor` e `image_armedcolor` (para botones con ícono o `SubImage`).
   - Soportar `border_default`, `border_armed` y `PaintBackgroundType` (`0` = plano, `2` = esquinas redondeadas según `ClientScheme.res`).
   - Resolver nombres simbólicos de `ClientScheme.res` (ej. `TanLight`, `Orange`, `TFDarkBrown`, `Blank`) y valores RGBA (`"235 226 202 255"`), mostrando el color real en los selectores.
2. **Vista previa en el lienzo y en *Editar en detalle...*:**
   - Renderizar el estado `default` en el lienzo usando `defaultBgColor_override` / `defaultFgColor_override` / `border_default` / `SubImage` cuando existan (cayendo a `bgcolor_override` / `fgcolor_override` solo si no hay overrides de botón).
   - En *Editar en detalle...*, agregar un conmutador rápido de vista previa (**Normal / Hover / Clic**) para comprobar cómo queda el botón al pasar el mouse o presionarlo en TF2.
   - Si el botón tiene `SubImage` como bloque hijo dentro del `.res`, leer y escribir sus claves (`"image"`, `"scaleImage"`, `"drawColor"`, `"wide"`, `"tall"`, `"xpos"`, `"ypos"`) sin duplicar ni romper la estructura del botón.

### 1.3 Navegación y edición directa de elementos hijos en paneles compuestos
1. **Detector de hijos visuales (`ChildElements`):**
   - Cuando el usuario seleccione un contenedor compuesto (ej. `Notifications_ShowButtonPanel`, `RankPanel`, `FriendsContainer`, `HudMenuEngyBuild`), el panel derecho y *Editar en detalle...* deben mostrar una sección **"Elementos internos (hijos)"** con la lista real de subbloques que dibujan el elemento (ej. `SubButton`, `SubImage`, `Notifications_CountLabel`, `RankBorder`, `Background`, etc.).
2. **Cambio instantáneo entre padre e hijo:**
   - Hacer clic en un hijo dentro de esa lista (o en la pestaña **Capas** expandiendo el nodo padre) selecciona directamente ese subbloque y carga **sus** propiedades reales en el inspector.
   - Mostrar una miga de pan compacta arriba del inspector (ej. `Notifications_ShowButtonPanel > SubButton`) con un botón **Volver al contenedor** para regresar en un clic.
3. **Creación controlada de subbloque cuando falte en plantilla:**
   - Si un botón o panel compuesto depende de un subbloque estándar (como `SubImage` o un `border`) que el `.res` base hereda por `#base` o código C++ del juego, ofrecer una acción clara para materializar o sobreescribir ese bloque en el `.res` activo sin dañar el archivo original.

### 1.4 Limpieza visual de *Editar en detalle...* (`ElementDetailWindow.xaml`)
- Alinear todos los bordes, botones, preview y listas de capas con la paleta **Blanco y Negro** (`FloatingCardBorderStyle`, `PaperInputTextBoxStyle`, `PaperComboBoxStyle`), eliminando restos de bordes azules del tema anterior.
- Aplicar **visibilidad condicional** en XAML (vía propiedades booleanas del ViewModel como `SupportsText`, `SupportsFont`, `SupportsImage`, `SupportsButtonStates`, `HasChildElements`) para que nunca aparezcan controles muertos que no afectan al elemento.

### Criterios de aceptación (Fase 1)
- Al seleccionar `Notifications_ShowButtonPanel`, el usuario puede entrar a `SubButton` / `SubImage` / `Notifications_CountLabel`, cambiar colores, bordes o ícono, y ver el cambio tanto en el lienzo como dentro de TF2.
- Un `CExImageButton` o `CExButton` muestra controles por estado (`Normal`, `Hover`, `Presionado`) en lugar de depender solo de `bgcolor_override` genérico.
- Un `EditablePanel` sin texto no muestra cajas de `Texto` ni `Tipo de fuente`.
- `dotnet build` (`0` errores/advertencias), `dotnet test` (100 % en verde + nuevas pruebas unitarias para clasificación y overrides de botones), UTF-8 BOM verificado.

---

## Fase 2 — `feat/anclajes-multiresolucion-y-ux`

### 2.1 Anclaje automático multi-resolución (`16:9`, `16:10`, `4:3`)
TF2 escala automáticamente la altura virtual (`480`) entre resoluciones de la misma proporción (`720p`, `1080p`, `1440p`, `4K` en `16:9`), pero el ancho virtual cambia entre `16:9` (`854`), `16:10` (`768`) y `4:3` (`640`). Para que el HUD no se recorte ni quede desfasado:

1. **Modelo de anclaje explícito en `HudElement` / Inspector:**
   - Añadir selector de anclaje horizontal (**Izquierda**, **Centro `c-`**, **Derecha `r`**) y vertical (**Arriba**, **Centro `c-`**, **Abajo `r`**), además de soporte claro para `f0` (relleno completo) y `pin_to_sibling`.
   - Mostrar en el inspector el valor VDF real resultante (ej. `c-120` o `r85`) junto con el desplazamiento numérico limpio para editar sin memorizar sintaxis de Valve.
2. **Conservación inteligente al arrastrar en el lienzo:**
   - Si un elemento ya tenía prefijo `c-` o `r`, al arrastrarlo en el lienzo **conservar su anclaje relativo** recalculando el offset respecto al centro o borde derecho/inferior del formato activo (`854/768/640 × 480`), en lugar de aplastarlo a coordenadas absolutas fijas.
   - Opción en barra o menú (**Anclaje automático por zona**): al mover un elemento nuevo o sin anclaje, sugerir/aplicar `c-` si queda en el tercio central y `r` si queda cerca del borde derecho o inferior.
3. **Verificación instantánea entre proporciones:**
   - Al alternar `16:9` → `16:10` → `4:3` en el dock inferior, recalcular al vuelo todas las posiciones ancladas y marcar con un indicador discreto si algún elemento queda parcial o totalmente fuera del área visible en `4:3` (`x < 0` o `x + wide > 640`).

### 2.2 Accesos y atajos pendientes tras el rediseño minimalista
1. **Atajos de teclado en el lienzo (`HudWorkspaceView`):**
   - `Ctrl+C` / `Ctrl+V` / `Ctrl+D` para copiar, pegar y duplicar elementos creados por el usuario (o bloques duplicables) con desplazamiento limpio (`+10 px`) y registro en `Undo/Redo`.
   - `Supr` (`Delete`) para eliminar elementos personalizados seleccionados (protegiendo elementos raíz/bloqueados de TF2).
   - Flechas del teclado (`1 px`, o `Shift + Flecha` = `10 px`) para ajuste fino de posición.
2. **Reexponer *Ajustes globales*:**
   - Restaurar el acceso a *Ajustes globales* (fuente global y color global del HUD) desde **Herramientas → Ajustes globales del HUD** (usando la lógica ya existente en `HudWorkspaceViewModel` dentro de un diálogo compacto estilo Blanco y Negro).
3. **Búsqueda rápida en `Elementos` / `Capas`:**
   - Añadir un cuadro de filtro compacto en la parte superior del panel izquierdo para filtrar pantallas o controles por nombre técnico o nombre visible en tiempo real.

### Criterios de aceptación (Fase 2)
- Un elemento anclado a `r` o `c-` mantiene su posición relativa al cambiar entre `16:9`, `16:10` y `4:3`, y se guarda con sintaxis VDF válida.
- `Ctrl+C`, `Ctrl+V`, `Ctrl+D` y flechas funcionan con `Ctrl+Z` / `Ctrl+Y`.
- *Ajustes globales* vuelve a ser accesible sin ensuciar el dock inferior del lienzo.

---

## Fase 3 — `feat/qa-tf2-e-importacion-huds`

### 3.1 Checklist de QA real en *Team Fortress 2*
Validar en partida real (bot match / servidor local) un HUD completo creado y exportado con **Instalar en TF2**:
1. **Menú principal:** fondo personalizado (`.vtf` normal + widescreen), música de inicio (`44100 Hz`), botones pequeños/compuestos editados en Fase 1 (`Notifications_ShowButtonPanel`, `RankPanel`, `Botón de acción TF2`, `JUGAR` movido con `TopBar`/`QuitButton`).
2. **Pantallas de clase y objetivo (Rama 6):**
   - Engineer: menús de **Construir** (`hudmenuengybuild.res`) y **Destruir** (`hudmenuengydestroy.res`).
   - Spy: menú de **Disfraz** (`hudmenuspydisguise.res`).
   - **Cronómetro KOTH** (`hudobjectivekothtimepanel.res`) en modo normal y `cl_hud_minmode 1`.
   - **Carreta / Payload** (`objectivestatusescort.res`) verificando que no desaparezcan iconos/colinas (`if_*`).
3. **Resoluciones reales en TF2:** probar el mismo HUD instalado en `1920×1080` (`16:9`) y `1280×960` o `1024×768` (`4:3`) verificando que los elementos con anclaje `c-` y `r` no se salgan de pantalla.
4. **Tema Claro / Oscuro en vivo:** alternar tema con proyecto abierto y revisar todos los modales (`Proyecto`, `Colores y Fuentes`, `Editar en detalle...`, `Ajustes globales`).

### 3.2 Importación robusta de HUDs de terceros (ToonHUD, budhud, ahud, etc.)
Mejorar `HudScreenParser` y el cargador de proyectos existentes para tolerar convenciones reales de HUDs de la comunidad:
1. **Resolución recursiva de `#base` personalizadas:**
   - Soportar cadenas `#base` relativas con `../`, subcarpetas personalizadas (ej. `#base "../../resource/ui/custom/..."`) y múltiples `#base` en un mismo archivo sin perder el orden de prioridad (el archivo hijo sobreescribe al `#base`).
   - Detectar ciclos `#base` para evitar bucles infinitos.
2. **Tolerancia a archivos y carpetas no estándar:**
   - Detectar variantes en `resource/ui/`, `customizations/` o `info.vdf` de HUDs comunitarios, mostrando advertencias no bloqueantes si un archivo usa macros o animaciones personalizadas en `scripts/hudanimations_*.txt` (preservándolas intactas al guardar).
3. **Pruebas unitarias de importación:** agregar fixtures simulando estructuras estilo ToonHUD / budhud para asegurar que abran, se previsualicen y guarden sin corrupción.

---

## Fase 4 (Opcional) — `feat/expansion-y-cierre-alcance`

Esta fase agrupa decisiones de producto que conviene definir antes de empaquetar:

1. **Pantallas HUD adicionales pendientes:**
   - **Vista de Espectador:** `resource/ui/spectator.res` (la salud de espectador `spectatorguihealth.res` y `freezepanel_basic.res` ya están implementadas desde Rama 2).
   - **Mann vs. Machine (MvM):** `resource/ui/hudmannvsmachinestatus.res` (oleada, créditos, estado de robots).
2. **Decisión sobre `Herramientas → Chat IA`:**
   - Actualmente aparece como `"Chat IA (Próximamente)"`.
   - **Opción A (Recomendada si quieres app 100 % offline y limpia):** retirar esa entrada del menú `Herramientas` para no dejar funciones placeholder en la app final.
   - **Opción B:** definir si se conectará a un proveedor externo más adelante en una versión posterior.
3. **Módulo de Modelos 3D (`ModelWorkspaceViewModel.cs`):**
   - Evaluar si se retoma la carga de texturas `.vtf`/`.vmt` en `Viewport3DX` y un asistente guiado con `studiomdl.exe` (detectado en la instalación de TF2 / Source SDK) para compilar `.qc` / `.smd` → `.mdl`/`.vvd`/`.vtx`, o si se mantiene marcado como experimental/pausado para la v1.0 enfocada en HUDs.

---

## Fase 5 (Solo al cerrar pruebas `F5`) — `chore/release-y-actualizaciones`

No ejecutar hasta confirmar que las Fases 1–3 están probadas en `F5` y dentro de TF2:

1. **Perfil de publicación `win-x64` (`dotnet publish`):**
   - Configurar perfil Release autocontenido (o framework-dependent) probando fuera del IDE que se copien íntegros `Templates/DefaultTF2/` (308+ archivos), diccionarios `.xaml`, fuentes e íconos.
   - Verificar rutas de escritura en `Documentos\TF2Studio\` y `tf/custom/` sin depender de la carpeta de instalación (por si se instala en `Program Files`).
2. **Actualizaciones automáticas (`IUpdateCheckService`):**
   - Conectar `CheckUpdatesAsync` en `HomeViewModel.cs` contra el endpoint de GitHub Releases del repositorio (`releases/latest`), comparando versión semántica (`v1.0.0` / `v2.x`) y mostrando aviso limpio con enlace directo de descarga en `HomeView`.
3. **Documentación final (`README.md` y `docs/screenshots/`):**
   - Capturas actualizadas del editor en Tema Claro y Tema Oscuro (Blanco y Negro), guía rápida de instalación en TF2 y lista completa de pantallas y herramientas soportadas.
