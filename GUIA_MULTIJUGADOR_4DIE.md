# 4Die: Fear to Lose — menú y lobby online, etapa 1

## Alcance implementado

El acceso **MULTIJUGADOR 2–4** se añade a `MenuScene` en ejecución. Abre el `MenuLobby`
original con sus personajes, expedientes, luces y selector. El botón **JUGAR** conserva
el recorrido individual. No se necesita ejecutar el generador del prototipo ni reasignar
referencias del Inspector.

- Creación de sala privada, código de invitación, copiar código y unión por código.
- Una sola conexión por proceso, gestionada por el `CoopSessionMenu` existente con
  Sessions y `WithRelayNetwork()`. No hay llamadas propias a `StartHost`/`StartClient`.
- NGO 2.13.3, Multiplayer Services 2.4.1 y las dependencias existentes, sin actualizar paquetes.
- Hasta cuatro participantes, con Alberto (0), Judy (1) y Andrés (2) repetibles.
- Selección y estado **Listo** autorizados por el host, transmitidos mediante mensajes
  de `CustomMessagingManager` sobre la misma conexión NGO. El remitente se obtiene de NGO;
  un cliente no envía el ID de otro participante. El HUD del lobby muestra P1–P4, TÚ y HOST.
- Cambiar de modelo desmarca Listo. Elegir de nuevo el mismo modelo lo conserva.
- Solo el host inicia, con 2–4 participantes y todos listos. Se congela el roster,
  se bloquean nuevas entradas en Sessions y se vuelve a validar la conexión antes de cargar.
- Carga de `Nivel3_3D` con `NetworkSceneManager.LoadScene`, comprobando `LoadEventCompleted`
  y clientes que excedan el plazo de carga.
- Salida, cierre de la sala por el host y retorno al formulario tras perder la conexión.
- El código, la selección online y Listo no se guardan en PlayerPrefs ni sustituyen
  `4die_save.json`. El modo individual conserva su personaje y progreso.

**El límite de esta entrega es la transición.** Al llegar a `Nivel3_3D` aparece una pantalla
de confirmación. Se deshabilitan únicamente las instancias de sus componentes de gameplay
antes de `Start`: no se ejecutan cuatro partidas individuales independientes ni se simula
que los personajes ya estén sincronizados. El nivel, prefabs y materiales del disco permanecen
intactos. La simulación del Guardián, movimiento de avatares, plataformas, daño, HUD de juego,
ruleta y condena quedan para etapas posteriores.

## Archivos modificados y añadidos

### Mejora del HUD del lobby

Esta mejora modifica únicamente `Assets/_Project/Scripts/Interfaz/LobbyInterfaz.cs` y esta
guía. Reutiliza `UIFabrica`, `LobbyCharacterSelector` y `CoopSessionMenu.Changed`; no cambia
mensajes de red, conexiones, reglas de inicio ni el gameplay del nivel.

- Panel izquierdo: crear/unirse, código de sala grande y permanente mientras se está conectado,
  botón de copiar con confirmación, selección local por botones y estado de conexión.
- Panel derecho: contador `1/4`–`4/4`, resumen de listos y cuatro tarjetas reutilizables.
  Cada tarjeta ocupada muestra `JUGADOR 1`–`JUGADOR 4`, `TÚ` cuando corresponde, `HOST`,
  personaje y `LISTO`/`NO LISTO`. Las plazas libres muestran `Esperando jugador` y `LIBRE`.
- El jugador local tiene una franja y un fondo propios. El estado se distingue por texto
  además del color. Las tarjetas se limpian y actualizan al salir o entrar participantes;
  los índices describen el orden actual del roster.
- Los botones de personaje reutilizan el selector 3D existente; A/D, flechas y clic sobre
  los modelos siguen disponibles. Se permiten personajes repetidos. Mientras se confirma
  una selección remota, el botón Listo espera la confirmación del host.
- El botón Iniciar partida se atenúa y deshabilita según `CoopSessionMenu.CanStart`.
  Una indicación explica si falta otro jugador, alguien no está listo o corresponde iniciar al host.
- Los elementos online se construyen en ejecución con referencias internas: no hay que
  asignar nuevos campos en el Inspector. El modo individual conserva su interfaz y escalado.
  Online usa `CanvasScaler.Expand` sobre 1920×1080 para mantener espacio para los paneles
  en relaciones de aspecto diferentes.

Prueba del HUD: crear una sala y verificar `1/4`, HOST y tres plazas libres; unir un cliente
y comprobar `2/4` y la marca TÚ correspondiente en cada pantalla. Elegir modelos distintos
y repetidos, marcar Listo, cambiar personaje y comprobar que el host cancela ese Listo.
Con todos listos solo el host debe tener Iniciar habilitado. Probar cuatro jugadores y
desconectar uno: debe bajar el contador y quedar una tarjeta libre sin datos antiguos.
Comprobar también copiar el código, crear/salir/volver a crear, el recorrido individual y
el layout en 1920×1080, 1366×768, 4:3 y ultrapanorámico. La compilación externa no verifica
la presentación visual ni sustituye estas pruebas en Play Mode y entre procesos.

| Archivo, relativo a la raíz | Cambio |
|---|---|
| `Assets/_Project/Multiplayer/Runtime/CoopSessionMenu.cs` | Reutiliza la conexión existente; ciclo de sesión, único NetworkManager, comandos/estado del lobby, aprobación, inicio y cierre. Conserva el menú de prueba de CoopPrototype. |
| `Assets/_Project/Multiplayer/Runtime/CoopLobbyState.cs` y `.meta` | Reglas del roster autorizadas por el servidor, sin dependencia de Unity. |
| `Assets/_Project/Multiplayer/Runtime/CoopStageOnePreview.cs` y `.meta` | Punto de llegada online seguro, sin ejecutar el gameplay individual. |
| `Assets/_Project/Scripts/SceneController.cs` | Añade el acceso online en ejecución, conservando los botones originales. |
| `Assets/_Project/Scripts/LobbyCharacterSelector.cs` | Selección online independiente; evita leer A/D al escribir códigos. |
| `Assets/_Project/Scripts/LobbyLocalBridge.cs` | Separa las acciones online de comenzar/seleccionar en individual. |
| `Assets/_Project/Scripts/Interfaz/LobbyInterfaz.cs` | Formulario de conexión, código, participantes, Listo e inicio del host dentro de la interfaz original. |
| `Assets/_Project/Scripts/Interfaz/UIFabrica.cs` | Campo TMP reutilizable con el estilo actual y detección de edición de texto. |
| `Assets/_Project/Scripts/Interfaz/InterfazGlobal.cs` | Evita cargas locales y presentaciones que pausen el proceso durante una sesión online. |
| `Assets/_Project/Scripts/Interfaz/MenuPausa.cs` | El menú de pausa individual no se activa en la vista online de esta etapa. |
| `Assets/_Project/Scripts/GameSessionManager.cs` | El guardado individual ignora la vista online, incluso al descargar el nivel. |
| `Assets/_Project/Multiplayer/Editor/CreateCoopPrototype.cs` | Conserva las escenas de compilación, su orden y su estado; solo añade el prototipo si faltaba. |
| `Assets/_Project/Multiplayer/Editor/CoopNetworkLifecycleChecks.cs` y `.meta` | Regresión manual de Play Mode para el bootstrap, reparación de referencias y tres arranques/cierres de NGO sin servicios remotos. |
| `Assets/_Project/Scripts/Editor/ConfigurarAnimacionMuerte.cs` | Automatismo opcional y apagado por defecto; conserva la revisión manual. |
| `Tests/CoopLobbyStateChecks.cs` | Pruebas ejecutables de las reglas del lobby, fuera de Assets. |
| `Tools/validate_coop_stage1.py` | Compilación C# contra DLL locales y ejecución de las pruebas, sin abrir Unity ni descargar paquetes. |
| `GUIA_MULTIJUGADOR_4DIE.md` y `README.md` | Alcance, validación, riesgos y procedimiento de prueba. |

No se modifican `.unity`, `.prefab`, materiales, animaciones, archivos `.meta` originales,
paquetes, lista actual de compilación, versión del Editor, Unity Cloud, credenciales ni Git.
Había un cambio previo en `ProjectSettings/Packages/com.unity.probuilder/Settings.json`;
esta implementación lo deja intacto.

## Verificación automatizada

Desde la raíz del repositorio:

```powershell
python Tools/validate_coop_stage1.py
```

Necesita .NET SDK y los `.csproj`/DLL generados localmente por Unity. Compila los scripts
de runtime y de Editor contra esas DLL, y ejecuta las reglas del lobby sin contactar UGS.
Las salidas se escriben en `Temp/CoopValidation`, ignorado por Git. No reemplaza la
importación, los generadores de código/ILPP, una build de Unity ni una prueba real de Relay.

Resultado de esta implementación: compilación C# de runtime y Editor correcta y **26
comprobaciones de reglas aprobadas**. Permanecen advertencias de API obsoleta y campos
serializados de scripts anteriores, además de una advertencia de referencias netstandard
del compilador externo. La prueba de conexión real queda pendiente del procedimiento siguiente.

## Prueba manual en Unity 6000.6.9f1

### Corrección de `NullReferenceException` al crear la sala

La línea que asignaba `manager.NetworkConfig.NetworkTransport` suponía que
`AddComponent<NetworkManager>()` creaba `NetworkConfig`. En NGO 2.13.3 ese campo no tiene
inicializador. Los gestores serializados por el Editor tienen configuración, pero uno
creado por código puede tenerla nula. `MenuScene` y `MenuLobby` no contienen un gestor
serializado; el de `CoopPrototype` sí tiene configuración, transporte y prefab registrados.

`CoopSessionMenu.PrepareNetworkManager` ahora:

- Crea el objeto inactivo, asigna explícitamente `new NetworkConfig` y `UnityTransport`,
  y lo activa después, para que `Awake`/`OnEnable` vean la configuración preparada.
- Reutiliza el gestor existente, incluido uno que haya quedado con configuración nula tras
  un intento fallido. Repara configuración, registro de prefabs y transporte solo si faltan.
- Exige que gestor y transporte estén en el mismo objeto raíz persistente, confirma que
  ese gestor sea el singleton que usa Sessions y rechaza duplicados con un error descriptivo.
- Conserva los registros de prefabs válidos. El lobby de esta etapa no genera avatares:
  su `PlayerPrefab` queda vacío y la aprobación impide la creación automática. El prefab
  y registro serializados del prototipo permanecen intactos.
- Continúa usando exclusivamente Sessions para crear/unir salas y configurar Relay/NGO.
  Al salir, espera el cierre de NGO, retira sus callbacks y permite reutilizar el gestor.

Para una regresión local sin servicios remotos: iniciar **Play desde MenuScene**, antes
de entrar a multijugador, y ejecutar **4Die > Multiplayer > Validar ciclo de NetworkManager
(Play Mode)**. La prueba crea sus objetos de ejecución, comprueba preparación idempotente,
reparación de configuración/registro ausentes y tres arranques/cierres locales de NGO en
puerto efímero. Al finalizar limpia sus objetos y escribe `PASS` en Console. No cambia escenas,
assets, credenciales ni configuración Cloud. Su arranque local directo es exclusivo de la
prueba; el juego mantiene Sessions como único flujo de conexión.

La prueba de Play Mode se incorpora para ejecutarla en Unity: **no se ha ejecutado desde
esta sesión de terminal**. Sí se ha verificado su compilación, junto con runtime y Editor,
contra las DLL instaladas. Para probar crear/unirse/salir realmente con Sessions y Relay,
seguir los pasos siguientes y repetir **crear → salir → crear** y **unirse → salir → crear**.
No hace falta añadir manualmente un NetworkManager a las escenas ni regenerar el prototipo.

1. Abrir el proyecto con **6000.6.9f1** y comprobar la Console. No ejecutar el generador.
   Comprobar que `MenuScene`, `MenuLobby` y `Nivel3_3D` siguen habilitadas en la compilación.
2. Abrir `MenuScene` y pulsar Play. Comprobar **JUGAR**, selección local, opciones y continuar.
   Volver al menú y entrar en **MULTIJUGADOR 2–4**.
3. En la primera instancia pulsar **CREAR SALA** y copiar el código. No es necesario que haya
   cuatro jugadores: el mínimo para iniciar es dos, contando al host.
4. Abrir una build Windows que arranque desde `MenuScene`. Entrar por multijugador,
   pegar el código y pulsar **UNIRSE**. Comprobar las dos filas en ambos procesos.
5. Elegir personajes distintos y después el mismo personaje en ambos procesos. Comprobar
   expedientes locales y selección de cada fila. Escribir una A/D en el campo del código
   no debe mover el selector.
6. Marcar **LISTO** en uno: el host todavía no puede iniciar. Marcarlo en todos: solo el
   host puede iniciar. Cambiar el personaje de un jugador: su Listo se cancela para todos.
7. Repetir con tres y cuatro procesos. Una quinta instancia debe recibir un error y no
   crear una quinta fila. El host solo, aunque esté listo, no puede iniciar.
8. Iniciar desde el host. Todos deben cargar `Nivel3_3D` y ver la confirmación de carga.
   No debe haber avatares de red generados ni gameplay activo en esta etapa. En cada proceso
   comprobar que existe exactamente **un NetworkManager**.
9. Salir desde un cliente y comprobar que el host actualiza el roster. Salir desde el host:
   los clientes deben volver al formulario de lobby. Probar desconexión durante el inicio
   o la carga: esta etapa aborta la sala y permite crear otra.
10. Probar código vacío, incorrecto, sala cerrada y pérdida de Internet. Tras el error debe
    poderse reintentar sin un segundo NetworkManager. Repetir crear/salir varias veces.
11. Probar host y cliente desde **redes diferentes** para validar Relay.
12. Salir al menú y volver a **JUGAR/CONTINUAR**. Comprobar que la selección y el progreso
    individual anteriores siguen disponibles. Repetir cerrando la aplicación desde la vista online.

Para Editor + build en la misma computadora, confirmar que UGS asigna **identidades distintas**.
Varias builds del mismo producto pueden compartir la caché de Authentication y PlayerPrefs.
La prueba más fiable usa computadoras distintas; para pruebas locales pueden configurarse
perfiles de Authentication independientes en una etapa de herramientas de desarrollo.
Esta entrega no cambia cuentas, credenciales ni perfiles guardados.

## Automatismos del Editor

- `4Die > Animaciones > Revisar animación de muerte ahora` conserva la herramienta manual.
- `4Die > Animaciones > Configuración automática` permite activar voluntariamente el
  automatismo anterior. Por defecto está apagado y no se ejecuta en batch mode. Si se activa,
  puede modificar controladores, importadores, escenas y el prefab de prueba, como antes.
- `CrearConfigInterfaz` solo crea el asset de interfaz si falta. El asset ya existe en el
  repositorio; no se ha cambiado ese comportamiento ni se ha recreado.
- El generador del prototipo sigue siendo una herramienta manual y puede regenerar sus
  propios recursos. Ya no sustituye la lista de escenas por una lista de una sola escena.

## Riesgos y trabajo pendiente

- La compilación C# y las pruebas de reglas no confirman disponibilidad de servicios remotos.
  El proyecto ya tiene un Cloud Project ID; esta entrega no lo religa ni activa servicios.
  UGS necesita Authentication y Relay disponibles para el proyecto y entorno existentes.
- No se ha automatizado Play Mode, la construcción de ejecutables ni conexiones reales a Relay.
- No hay entrada tardía al nivel, reconexión de partida ni migración de host. El host cierra
  la sala al salir. Un fallo durante la transición devuelve a un lobby nuevo.
- Se conserva el estado de selección y Listo durante la sesión mediante NGO. No es todavía
  el estado persistente de salud/secuelas para las siguientes etapas.
- El layout añadido usa la resolución de referencia existente, 1920×1080. Verificar escalado,
  fuentes y legibilidad en 1366×768 y otras relaciones de aspecto.
- Las advertencias de API obsoleta ya presentes y las inconsistencias anteriores de nombres
  archivo/clase requieren revisión en Unity. `MetaLaberinto` sigue faltando en TagManager:
  no se corrige aquí porque el gameplay local y sus ajustes están fuera del alcance pedido.

---

# Referencia histórica: prototipo aislado

Las instrucciones siguientes documentan la entrega inicial de `CoopPrototype`. Para probar
la etapa actual, usar el procedimiento anterior; no hace falta regenerar recursos ni vincular
otro proyecto Cloud. Las limitaciones históricas pueden haber cambiado.

## Alcance de esta entrega

- Conserva sin editar las escenas **MenuScene** y **MenuLobby**, personajes, materiales y scripts del grupo.
- Agrega prototipo aislado en `Assets/_Project/Multiplayer`.
- Agrega dependencias `com.unity.netcode.gameobjects` y `com.unity.services.multiplayer` al `manifest.json`.
- Proporciona creación/unión a sesiones por código usando Unity Gaming Services y Relay.
- Movimiento WASD con **autoridad del servidor** y sincronización `NetworkTransform`.
- Puzle cooperativo con dos placas que deben ocupar **dos jugadores diferentes** para abrir una puerta para todos.

## Primeros pasos en Unity 6000.6.9f1

1. Abrir una **copia** del proyecto en Unity 6000.6.9f1, desde la rama `feat/multiplayer-coop`.
2. Esperar resolución de paquetes en Package Manager. Si aparece error de resolución, **no cambiar versión del Editor** y registrar el error.
3. En Unity Dashboard, vincular el proyecto a un Unity Cloud Project ID, habilitar Authentication, Lobby y Relay según el flujo de Multiplayer Services. Necesita Internet y cuenta con permisos.
4. Seleccionar menú `4Die > Multiplayer > Crear prototipo de prueba`. Se generan un prefab y una escena en `Assets/_Project/Multiplayer/Generated/`.
5. Abrir `CoopPrototype.unity` y pulsar Play. Seleccionar **Crear sala**. Copiar el código de la interfaz.
6. Crear una build Windows del prototipo y ejecutar en una segunda computadora, usando **Unirse con código**. Para las primeras pruebas se puede usar Editor + build en la misma computadora.
7. Acercar dos personajes distintos a las placas A y B. La puerta debe desaparecer simultáneamente en ambos clientes.

## Precauciones

- La construcción de la escena *modifica temporalmente el listado de escenas de Build Settings en tu rama*. El generador no modifica las escenas `MenuScene` ni `MenuLobby`.
- Este proyecto NO ha sido compilado en el Unity Editor aquí; requerirá comprobación de API, importación y funcionamiento real.
- No integra aún el menú del grupo, modelos Judy/Alberto/Andrés, cámara Cinemachine, animaciones, colisiones avanzadas, progresión de niveles, reconexión ni host migration.
- El controlador del prototipo es deliberadamente básico; las placas se validan en el servidor, pero todavía no hay un sistema completo de seguridad ni anti-trampas.
- En cada nueva ejecución, el editor puede crear o actualizar metadatos y archivos Generated; revisa `git status` antes de llevar algo al repositorio.
- NO agregues `Library/`, `Temp/`, `Logs/`, `UserSettings/` a Git. La integración al `main` debe realizarse mediante Pull Request y coordinación del equipo.
- Si el equipo ya está modificando `Packages/manifest.json`, revisen los cambios antes del merge.

## Pruebas pendientes (no simuladas)

- Resolución de paquetes y compilación C# en Unity 6000.6.9f1.
- Vinculación Authentication / Lobby / Relay.
- Conexión real a través de dos redes distintas.
- Spawns, posiciones y sincronización entre cuatro jugadores.
- Apertura de puerta y desconexión de participantes.

## Documentación Unity

- https://docs.unity.com/en-us/mps-sdk/manage-session-network-connection
- https://docs.unity.com/en-us/mps-sdk/join-session
