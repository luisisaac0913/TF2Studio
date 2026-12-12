# Plan Arquitectónico: Mapa de Capas (Z-Order), Jerarquía Visual y Grafo de Dependencias en TF2 Studio

## 1. Diagnóstico del problema actual

En los archivos `.res` de *Team Fortress 2* (VGUI2), la visibilidad y posición final de un control no dependen solo de sus propiedades locales (`xpos`, `ypos`, `wide`, `tall`, `zpos`), sino de cuatro factores acoplados:

1. **Solapamiento por `zpos` invertido o ausente:** En pruebas reales (`charinfopanel.res` + `classloadoutpanel.res`), `BackgroundFooter` y `FooterLine` quedan por encima de botones inferiores izquierdos (`zpos` mayor o igualdad de `zpos` con orden posterior en el VDF), ocultándolos parcialmente en el juego y dificultando su selección en el IDE.
2. **Dependencias posicionales ocultas (`pin_to_sibling`):** Mover o redimensionar un elemento ancla desplaza o descoloca a todos los controles que apuntan a él mediante `pin_to_sibling`, `pin_corner_to_sibling` y `pin_to_sibling_corner` (o de forma inversa, mover un hijo anclado sin romper el vínculo produce coordenadas inesperadas).
3. **Acoplamiento C++ y contenedores padre-hijo:** Controles como `TopBar`, `QuitButton`, `RankPanel` / `RankModelPanel`, `ClassLoadoutPanel` o `HudWeaponAmmo` tienen restricciones de motor en C++ (dimensiones heredadas, centrado automático, visibilidad controlada por código del juego).
4. **Reutilización entre pantallas:** Varias pantallas comparten subpaneles (`charinfoloadoutsubpanel.res`, `statsummary_embedded.res`, `pvprankpanel.res`, `hudlayout.res`), por lo que editar un control sin conocer sus pantallas consumidoras rompe otros menús.

---

## 2. Evaluación de paquetes NuGet (.NET 10 / WPF)

Se evaluaron paquetes compatibles con `.NET 10`, arquitectura MVVM estricta y separación de capas (`TF2Studio.HUD` en C# puro sin dependencias de UI; `TF2Studio.App` en WPF con tema B&W `{DynamicResource}` sobre `WPF-UI 4.3.0`).

### 2.1 Notificaciones y alertas no bloqueantes (Toast / Snackbar)

| Paquete | Versión / Estado | Compatibilidad .NET 10 | Rol técnico / visual | Veredicto |
| :--- | :--- | :--- | :--- | :--- |
| **WPF-UI** (`Snackbar` / `InfoBar`) | `4.3.0` (ya instalado) | Nativa | Notificaciones integradas en la ventana del IDE con soporte automático de tema `{DynamicResource}`. | **Recomendado (Principal)** |
| **Notification.Wpf** | Activo (`Notification.Core` + `Notification.Wpf`) | `net10-windows` | Builder API (`NotificationBuilder`), cola de prioridades y toasts flotantes sobre la esquina o ventana. | Opcional si se desean toasts flotantes externos |
| **ToastNotifications.Net** / **WPF-Toast** | `2.6.0` (2023) / `1.0.0` (2021) | `net7.0` / obsoleto | Licencias/mantenimiento antiguos (LGPL-3.0 / sin actualizaciones recientes). | **Descartado** |

### 2.2 Grafo de dependencias y detección de ciclos (`pin_to_sibling`)

| Paquete | Versión / Estado | Compatibilidad .NET 10 | Rol técnico | Veredicto |
| :--- | :--- | :--- | :--- | :--- |
| **DagAlgorithms.Net** | `0.3.0` (nov 2026, sin dependencias) | `.NET` moderno / C# puro | `DirectedGraph<T>`, `TopologicalSort()` y `TryDetectCycle()` con secuencia exacta del ciclo. | **Recomendado (en `TF2Studio.HUD`)** o implementación propia equivalente |
| **QuikGraph** | `2.5.0` (jul 2022, MS-PL) | `.NET Standard 2.0` | Librería general de grafos muy pesada para solo DAG y detección de ciclos. | **Descartado** |

### 2.3 Mapa de capas, conectores visuales y zoom/pan del lienzo

| Paquete / Enfoque | Versión / Estado | Compatibilidad .NET 10 | Rol visual | Veredicto |
| :--- | :--- | :--- | :--- | :--- |
| **WPF Nativo (`Adorner` + `Canvas` + `Path`)** | Nativo en WPF | Nativa | Rectángulos coloreados por banda `Z`, etiquetas de capa y flechas direccionales (`pin_to_sibling` / padre-hijo) sincronizadas con el zoom actual del lienzo. | **Recomendado** (cero dependencias, control total del renderizado) |
| **ZoomAndPan.Wpf** | `2.0.0` (sin dependencias) | `net10.0-windows7.0` | Zoom animado, drag-to-zoom, minimapa y ajuste al viewport (`Wpf.Controls.PanAndZoom` 2.3.4 está deprecado). | Opcional para fase posterior si se agrega minimapa |

**Conclusión de dependencias:** No se requiere inflar el proyecto con múltiples NuGet. Con **`WPF-UI 4.3.0`** (ya instalado) para `Snackbar`/`InfoBar`, **WPF nativo** para la vista de Mapa de Capas y flechas direccionales, y **`DagAlgorithms.Net 0.3.0`** (o un analizador DAG ligero de ~120 líneas en `TF2Studio.HUD`) se cubre el 100 % de los requisitos técnicos y visuales.

---

## 3. Arquitectura propuesta y plan por fases

### Paso 1 — Auditoría pantalla por pantalla (3 pantallas piloto)

Antes de escribir código de UI, se mapeará el árbol real de controles de 3 pantallas representativas usando sus `.res` de referencia (`Templates/DefaultTF2/` y `PruebaFinal`):

1. **Menú complejo con subpaneles y solapamiento real:** `resource/ui/charinfopanel.res` + `resource/ui/charinfoloadoutsubpanel.res` + `resource/ui/classloadoutpanel.res` (caso de la captura: `BackgroundFooter` / `FooterLine` tapando botones inferiores).
2. **Menú principal con acoplamiento C++ y `pin_to_sibling`:** `resource/ui/mainmenuoverride.res` + `resource/ui/pvprankpanel.res`.
3. **HUD en partida con contenedor maestro:** `scripts/hudlayout.res` + `resource/ui/hudplayerhealth.res`.

Para cada pantalla se generará una tabla de inventario en `docs/` con los siguientes campos por elemento:

| Campo | Descripción |
| :--- | :--- |
| `ElementId` | Nombre exacto del bloque en el `.res` (ej. `BackgroundFooter`, `TFLogoImage`). |
| `ZPos` | Valor real de `zpos` en TF2 (y si es implícito `0`). |
| `LayerRole` | Rol normalizado en el IDE: `Fondo`, `Contenedor`, `Control/Botón`, `Decoración`, `Diálogo/Overlay`. |
| `Positioning` | `xpos`, `ypos`, `wide`, `tall` y sistema de coordenadas (`c`, `r`, `f`, `rs`, `p`). |
| `DependsOn` | Elemento del que depende (`pin_to_sibling`, padre contenedor, o `hudlayout.res`). |
| `DependedBy` | Lista de elementos que dependen de él. |
| `Moveability` | `Libre`, `Anclado (rompible/desvinculable)`, `Bloqueado por C++`, `Solo tamaño`. |
| `SharedInScreens` | Otras pantallas `.res` donde se reutiliza o incrusta el mismo bloque. |

---

### Paso 2 — Jerarquía Z por defecto en el IDE y Vista "Mapa de Capas"

#### 2.1 Jerarquía visual obligatoria en el IDE
En el lienzo del IDE (sin alterar destructivamente el `.res` original hasta que el usuario lo guarde/ajuste, o ofreciendo corrección explícita de `zpos`), el orden de renderizado base seguirá una jerarquía estricta por bandas:

`Fondo (Banda 0: z <= -10)  ←  Contenedores/Paneles (Banda 1: -9..0)  ←  Botones y Controles Interactivos (Banda 2: 1..19)  ←  Diálogos, Tooltips y Overlays (Banda 3: z >= 20)`

- **Detección automática de oclusión:** Un servicio puro en `TF2Studio.HUD` (`HudLayerOcclusionAnalyzer`) calculará la intersección geométrica (`Rect.IntersectsWith`) entre elementos del mismo nivel o distinto `zpos`.
- Si un `Fondo` o elemento decorativo tiene `zpos >= Control.zpos` y lo cubre total o parcialmente (como `BackgroundFooter` sobre los botones inferiores en `charinfopanel.res`), el IDE lo marcará como **Oclusión detectada** y ofrecerá un botón de un clic: **"Enviar fondo atrás (`zpos` seguro)"**.

#### 2.2 Modo visual "Mapa de Capas" (inspirado en el diagrama de referencia)
Se agregará un toggle en la barra superior del lienzo (`Vista Normal` | `Mapa de Capas`):

- **Codificación por color según banda/capa `Z`:** Cada elemento oculta su textura decorativa compleja y se dibuja como un bloque geométrico limpio con relleno semitransparente y borde sólido asignado a su nivel `Z` (paleta fija de alto contraste: ej. Rojo = Fondo base, Amarillo = Contenedor nivel 1, Cian = Panel nivel 2, Verde = Controles/Botones nivel 3, Guinda/Morado = Sub-elementos internos, Blanco = Diálogos/Cabeceras).
- **Etiqueta compacta en esquina:** Muestra `ElementId · Z:<valor>` dentro de cada caja únicamente en este modo.
- **Panel lateral / Leyenda sincronizada:** Lista las capas agrupadas por banda Z con indicador de colisión/oclusión (`⚠ Cubre a 2 controles`) y botón rápido para subir/bajar banda Z.

---

### Paso 3 — Descomposición de dependencias y alertas en tiempo real

#### 3.1 Modelo del Grafo de Dependencias (`HudDependencyGraph`) en `TF2Studio.HUD`
Se construirá un grafo dirigido (DAG) al cargar cada pantalla:

- **Aristas `PinToSibling`:** `Hijo --(pin_to_sibling + esquina)--> PadreAncla`.
- **Aristas `ContainerChild`:** `Hijo --(offset relativo)--> ContenedorPadre`.
- **Aristas `EngineCoupled`:** Reglas conocidas de C++ (ej. `RankPanel` ↔ `RankModelPanel`, `TopBar` ↔ `QuitButton`).
- **Validación de ciclos:** Si un usuario intenta anclar A → B cuando B → A ya existe, `TryDetectCycle()` bloquea la operación antes de escribir en el VDF.

#### 3.2 Marcadores visuales direccionales en el lienzo
Al seleccionar o arrastrar cualquier elemento `X` en el lienzo:

1. **Si `X` depende de otro (`X.DependsOn != null`):** Se dibuja una flecha punteada **desde `X` hacia su ancla `A`** con un pin/candado en `A` y una etiqueta breve: `Anclado a <A> (pin_to_sibling)`.
2. **Si otros dependen de `X` (`X.DependedBy.Count > 0`):** Se resaltan los contornos de todos los dependientes y se dibujan flechas direccionales **desde `X` hacia cada dependiente**, indicando cuántos elementos se verán afectados al moverlo.
3. **Si `X` es no movible por C++ (`Moveability == Bloqueado por C++`):** Se muestra borde de advertencia y se bloquea el arrastre accidental o se explica qué propiedad sí es editable.

#### 3.3 Alertas `ToastNotification` (`Snackbar` / `InfoBar` de `WPF-UI`)
Para evitar interrumpir con ventanas modales:

- **Al seleccionar un elemento dependiente:** Toast informativo discreto (3–4 s) indicando: `"<Elemento> depende de <Ancla> (pin_to_sibling). Moverlo puede desfasar su posición relativa."` con acción rápida **"Desanclar a coordenadas libres"**.
- **Al seleccionar/arrastrar un ancla con dependientes:** Toast de advertencia indicando: `"<Elemento> tiene N elementos anclados (<Lista>). Al moverlo se recalcularán o desplazarán."`
- **Al detectar oclusión de fondo sobre botones:** `InfoBar` no bloqueante en la parte superior del editor con acción directa **"Corregir Z-Order del fondo"**.

---

### Paso 4 — Criterios de validación y pruebas

1. **Pruebas unitarias (`TF2Studio.Tests`):**
   - Construcción del DAG sobre las 3 pantallas piloto (`charinfopanel.res`, `mainmenuoverride.res`, `hudplayerhealth.res`).
   - Detección de ciclos en `pin_to_sibling`.
   - Detección de oclusión `BackgroundFooter` sobre botones inferiores en `charinfopanel.res`.
   - Verificación de preservación lossless del VDF al aplicar corrección de `zpos` o desanclado de `pin_to_sibling`.
2. **Compilación y suite completa:** `dotnet build` (`0` errores, `0` warnings) y `dotnet test` con el 100 % de las pruebas en verde.
3. **Prueba real en TF2 (`tf\custom\PruebaFinal`):** Exportar `charinfopanel.res` con `zpos` corregido y confirmar en juego que los botones inferiores izquierdos quedan visibles y clickeables por encima de `BackgroundFooter`.
