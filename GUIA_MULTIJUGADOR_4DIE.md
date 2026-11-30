# 4Die: Fear to Lose — integración multijugador inicial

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
