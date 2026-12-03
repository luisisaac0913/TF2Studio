# Especificación técnica y documento maestro del producto

## TF2 Studio — Editor visual de HUDs y modelos para Team Fortress 2

Documento de definición del producto  
Windows Desktop  
Versión de especificación 2.1 (Actualizada con mejoras del Editor en detalle y control de elementos)

---

# 1. Definición del producto

## 1.1. ¿Qué es TF2 Studio?

TF2 Studio es una aplicación de escritorio para Windows diseñada para **personalizar HUDs y gestionar modelos 3D de Team Fortress 2 de forma visual y sencilla**, pensada para jugadores que no saben programar ni editar archivos `.res` o `.vmt`.

**Principio base (v2.x):**  
TF2 Studio **no crea HUDs desde cero** ni obliga a construir un HUD desde una hoja en blanco. Trabaja sobre una **plantilla base real de TF2**:

* Se toma como **referencia estructural** un HUD probado (como **ToonHUD**) únicamente para saber **qué archivos `.res`, carpetas y paneles son los que realmente se usan y cuáles se omiten** en un HUD funcional.
* Los archivos y estilos iniciales de la plantilla (`Templates/DefaultTF2/`) corresponden a los **archivos por defecto de Team Fortress 2** extraídos de `tf2_misc_dir.vpk` (no al estilo visual de ToonHUD).
* Al crear un proyecto HUD nuevo, TF2 Studio **copia esa plantilla base real** dentro de la carpeta del proyecto y el usuario modifica visualmente lo que ya existe (colores, fuentes, posiciones, tamaños, imágenes PNG convertidas automáticamente a `.vtf`/`.vmt`, o elementos añadidos).

**Filosofía fundamental:**

> El usuario diseña lo que quiere ver sobre una base que ya funciona en el juego, sin tener que aprender cómo funcionan los archivos internos de Source Engine.

## 1.2. Público objetivo

| Público | Necesidad | Prioridad |
| ----- | ----- | ----- |
| Jugadores sin experiencia técnica | Personalizar su HUD o instalar modelos fácilmente | Principal |
| Usuarios que modifican HUDs | Ajustar pantallas concretas (Inventario, Tienda, Clase, etc.) | Principal |
| Creadores de contenido / modders | Probar cambios visuales, importar PNG/GIF o incrustar modelos en `tf/custom/` | Alta |

## 1.3. Lo que NO será la aplicación

* Un generador de HUDs desde cero sin archivos base de TF2.
* Un reemplazo de Source Engine ni un modelador 3D como Blender.
* Un editor de código obligatorio para el usuario.
* Una herramienta que dependa de conexión a Internet para editar o exportar.

---

# 2. Flujo de pantallas y diseño exacto de interfaz (Basado en bocetos)

La aplicación se organiza en **4 vistas principales simples y directas**, priorizando claridad sobre paneles complejos.

## 2.1. Pantalla 1 — Inicio y Nuevo Proyecto

### Vista principal (`TF2 Studio`)
* **Columna izquierda:**
  * Barra de búsqueda superior para filtrar proyectos.
  * Lista de proyectos creados/recientes (ej. `MIHUDTF2`), cada uno con menú contextual (`...`) con tres acciones directas: **Abrir**, **Cambiar nombre** y **Borrar**.
* **Columna derecha:**
  * Botón grande **Nuevo proyecto**.
  * Botón grande **Cargar proyecto** (abrir proyecto existente o carpeta de HUD).
  * En la parte inferior: botón **Buscar actualizaciones** y etiqueta de versión (`Version 1.0.0`).

### Modal / Vista **Nuevo proyecto**
* **Lado izquierdo:**
  * Campo **Nombre del proyecto**.
  * Campo **Ubicación del proyecto** (con selector de carpeta).
  * Botón **Crear**.
* **Lado derecho (Selector visual de tipo de proyecto):**
  * Dos tarjetas grandes lado a lado con imagen representativa:
    1. **HUD** (tarjeta azul): crea un proyecto copiando la plantilla base real de TF2.
    2. **Modelo** (tarjeta roja): abre el flujo de gestión/visualización de modelos 3D.

## 2.2. Pantalla 2 — Editor de HUD

### Barra superior de menú
* **Archivo:** `Nuevo`, `Abrir HUD`, `Guardar`, `Exportar` (exportar a carpeta o instalar en `tf/custom/`), `Configuración` (tema y carpeta TF2).
* **Ver:** `Elementos ocultos` (mostrar u ocultar en el editor elementos que estén ocultos).
* **Herramientas:** `Chat IA` (asistente opcional futuro).

### Distribución de 3 columnas + ajustes globales

1. **Panel izquierdo (dividido en dos bloques):**
   * **Bloque superior — `Elementos` (Árbol de pantallas del HUD):**
     Estructura tipo árbol enfocada en las secciones reales del HUD (`Menú` → `Inventario`, `Tienda`, `Selector de modo`, `Clase`, `Equipamiento`, `Menú principal`; `En partida` → `Salud`, `Munición`, `Marcador`, `Tiempo de partida`, `Carga Medic`). Al hacer clic en una pantalla, se carga en el lienzo central.
   * **Bloque inferior — `Agregar elementos`:**
     Paleta simple y directa con 5 opciones: `Texto`, `Cuadrado`, `Círculo`, `PNG` (convierte a `.vtf`/`.vmt` automáticamente) y `GIF`.

2. **Zona central (Lienzo + Ajustes globales):**
   * **Lienzo visual de la pantalla seleccionada:**
     * Los elementos del HUD se muestran encerrados en su **"hitbox" (caja de selección)** para moverlos o redimensionarlos libremente (resolviendo `pin_to_sibling` en cascada para evitar botones apilados y mostrando nombres amigables en español).
     * **Clic derecho sobre un elemento (o botón `Editar en detalle...`):** abre el modal avanzado **Editar en detalle**, que incluye:
       1. **Vista fiel del elemento en solitario:** muestra ese componente con sus subelementos, fondo, fuente, imagen y borde real de TF2.
       2. **Capas (`zpos`):** lista de capas del componente con botones para **subir o bajar** elementos (permitiendo colocar imágenes PNG/VTF detrás del contenido original o al frente).
       3. **Bordes y fondos personalizados:** botón para **quitar el borde original de TF2** (`border "NoBorder"` / `paintborder "0"`) y opciones para **poner un borde personalizado** (color, grosor, esquinas o imagen PNG de marco).
   * **Barra inferior del centro — `Ajustes globales`:**
     * `Color de fuente` (con selector visual de color, aplica a todo el HUD en `ClientScheme.res`).
     * `Tipo de fuente` (aplica a todo el HUD en `ClientScheme.res`).

3. **Panel derecho — `Elemento seleccionado`:**
   * Muestra únicamente las propiedades esenciales y comprensibles del elemento seleccionado:
     * `Color de fondo` (con selector visual de color).
     * `Color de fuente` (con selector visual de color).
     * `Tipo de fuente`.
     * `Tamaño` (`wide` / `tall`).
     * `Opacidad` (`alpha`).
     * `Posición` (`xpos` / `ypos`), `Texto` (`labelText`), `Visible en el HUD`.
     * Botón **`Editar en detalle...`** y botón **`Eliminar elemento`** (también con tecla `Supr`, reversible con `Ctrl+Z`).

## 2.3. Pantalla 3 — Selector de Modelo (Al elegir tipo "Modelo")

Al crear o abrir un proyecto de tipo **Modelo**, se presenta primero una pantalla simple con dos tarjetas grandes:
* **Arma**
* **Personaje**

## 2.4. Pantalla 4 — Editor / Visor de Modelos 3D

Distribución en 3 columnas:

1. **Panel izquierdo — `Lista de armas` (o `Lista de personajes`):**
   * Lista de todas las armas o personajes base de TF2; al seleccionar uno, se carga en el visor central.
2. **Centro — Visor 3D:**
   * Renderiza el modelo 3D por defecto de TF2 (o el importado por el usuario) permitiendo rotarlo y acercarlo.
3. **Panel derecho — `Importar modelo` y exportación:**
   * Botón superior **`IMPORTAR`**: permite cargar un modelo propio y **comprueba automáticamente que cumpla los requisitos** para añadirse a TF2.
   * Botones inferiores:
     * **`Descargar`**: empaqueta y descarga el modelo listo en un archivo `.zip`.
     * **`Incrustar en TF2`**: crea automáticamente las carpetas necesarias dentro de `tf/custom/` para que el modelo cargue al abrir Team Fortress 2.

---

# 3. Estrategia técnica de archivos TF2 (Plantilla Base Real)

## 3.1. Cómo se construye la plantilla base del HUD
1. Se utiliza la estructura de archivos de un HUD probado (como **ToonHUD**) **únicamente como mapa de referencia** para identificar qué archivos `.res` y carpetas intervienen en las pantallas editables (`HudLayout.res`, `ClientScheme.res`, `resource/ui/...`, `info.vdf`, etc.) y descartar archivos irrelevantes.
2. Los archivos base se alimentan con los **valores y estilos por defecto de Team Fortress 2** (extraídos de `tf2_misc_dir.vpk`), guardados como plantilla maestra en `Templates/DefaultTF2/` (305 archivos).
3. Al crear un proyecto **HUD**, TF2 Studio **copia esa plantilla base** al proyecto del usuario.
4. El editor lee y modifica los bloques correspondientes en esos `.res` / `ClientScheme.res` (usando formato **KeyValues / VDF**), **conservando intactas todas las propiedades y archivos que el usuario no tocó** y sin sobrescribir estilos de botones nativos (`CExImageButton`) que el usuario no haya editado.

## 3.2. Qué soporta el parser y adaptador VDF/RES
* Lectura y escritura sin pérdida de sintaxis **KeyValues (VDF)** de Source Engine (`#base`, `[$WIN32]`, comentarios).
* Soporte de coordenadas VGUI de TF2 (`120`, `c-100`, `r50`, `f0`, `pin_to_sibling`).
* Modificación global de colores y fuentes en `ClientScheme.res` para los **Ajustes globales**.
* Conversión automática en C# puro de `PNG` → `.vtf` (v7.2 RGBA8888) + `.vmt` (`UnlitGeneric`) al importar imágenes.

---

# 4. Arquitectura de solución (.NET 10 + WPF)

```text
TF2Studio/
├── docs/
│   ├── tf2studio (1).md
│   └── PROGRESS.md
├── Templates/
│   └── DefaultTF2/               # Plantilla base real de TF2 (305 archivos)
├── src/
│   ├── TF2Studio.App/            # UI WPF (WPF-UI, Vistas de las 4 pantallas, ViewModels, Controles)
│   ├── TF2Studio.Core/           # Entidades, DTOs, Enums, Result<T>, Validaciones
│   ├── TF2Studio.Application/    # Casos de uso (Proyectos, Plantilla Base, Undo/Redo, Exportación)
│   ├── TF2Studio.Infrastructure/ # FileSystem, Guardado Atómico, Serilog, Detección de TF2/Steam
│   └── TF2Studio.HUD/            # Parser/Serializer VDF (.res), VTF/VMT, Layout VGUI, Pantallas
└── tests/
    └── TF2Studio.Tests/          # Pruebas unitarias xUnit
```

*(En la Fase 7 de Modelos 3D se añadirá `TF2Studio.Models/` con `HelixToolkit.Wpf.SharpDX` + `Assimp`, sin bloquear el desarrollo del editor de HUD).*

---

# 5. Plan de Implementación por Fases

| Fase | Nombre | Alcance concreto |
| ----- | ----- | ----- |
| **1** *(Hecha)* | Base de aplicación | Solución `.NET 10`, DI, Serilog, `WPF-UI`, Tema Oscuro/Claro |
| **2** *(Hecha)* | Gestión de proyectos base | Guardado atómico `.tf2studio.json`, recientes, backups y preferencias |
| **3** *(Hecha)* | Alineación UI + Plantilla Base TF2 | Inicio y Nuevo Proyecto según bocetos + copia de `Templates/DefaultTF2/` (305 archivos) |
| **4** *(Hecha)* | Motor VDF (`.res`) + Árbol de pantallas | Parser/serializador KeyValues (VDF) sin pérdida y árbol de pantallas `Menú` / `En partida` |
| **5** *(Hecha)* | Editor Visual de HUD | Lienzo interactivo con hitboxes, `Agregar elementos`, `Ajustes globales` e inspector derecho |
| **6** *(Hecha)* | Exportación, `tf/custom/`, Color y PNG→VTF | Selector visual de color, conversión automática `PNG` → `.vtf`/`.vmt`, validación e instalación segura en `tf/custom/` con detección de otros HUDs |
| **6.5** *(Siguiente)* | **Pulido del Editor y "Editar en detalle" v2** | Botón **Eliminar elemento**, corrección para no sobrescribir fondos de botones nativos (`CExImageButton`), desapilado `pin_to_sibling`, y **Editar en detalle** con vista fiel en solitario, capas (`zpos`), quitar borde original y bordes/marcos personalizados |
| **7** | **Módulo de Modelos 3D (`Arma` / `Personaje`)** | Pantalla selector `Arma` vs `Personaje`, lista de modelos de TF2 a la izquierda, visor 3D central (`HelixToolkit`), botón `IMPORTAR` con validación, `Descargar` (.zip) e `Incrustar en TF2` en `tf/custom/` |
| **8** | **Pulido y Empaquetado** | Pruebas de integración con TF2 real, opción `Buscar actualizaciones`, pulido visual e instalador para Windows |

---

# 6. Reglas de desarrollo obligatorias

1. **Nunca crear HUDs desde cero:** todo proyecto HUD parte de la plantilla base real de TF2 o de un HUD importado.
2. **Conservar siempre lo no editado:** el serializador `.res` nunca debe borrar propiedades ni bloques originales de TF2 que el editor no haya modificado, ni asignar colores de muestra del editor a controles existentes sin acción del usuario.
3. **Interfaz fiel a los bocetos:** mantener las pantallas simples, sin llenar la pantalla de paneles técnicos innecesarios.
4. **Separación MVVM:** cero lógica de negocio en code-behind (`*.xaml.cs`).
5. **Registro de avance:** actualizar `docs/PROGRESS.md` al concluir cada fase y verificar `dotnet build` + `dotnet test` antes de pasar a la siguiente.