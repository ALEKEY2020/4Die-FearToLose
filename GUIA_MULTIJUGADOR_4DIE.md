# 4Die: Fear to Lose — lobby online y aparición de jugadores

## Estado para revisión

Las pruebas recientes de protocolo 6 con Editor y build y dos participantes confirmaron movimiento, salto, animaciones, daño ambiental gradual, sincronización básica, colisiones, Guardián y modo individual. Quedan pruebas de integración, latencia, desconexión durante la partida y sesiones de 3–4 participantes. Las secciones de cada etapa conservan sus instrucciones y resultados históricos.

## Corrección de entradas y diagnóstico de daño del protocolo 6

### Movimiento y animación del segundo jugador

NGO 2.13.3 procesa los mensajes entrantes en `EarlyUpdate`. Antes el Host marcaba
la recepción con `Time.unscaledTimeAsDouble`, que dentro de `FixedUpdate` devuelve
el tiempo del paso fijo. Un paquete recién recibido en el fotograma podía quedar
por delante de ese paso. El buzón lo trataba como vencido, borraba la pulsación
pendiente y el motor ponía la velocidad horizontal a cero. Esto afecta al
desplazamiento real, a la altura del salto y a la mezcla de animación que deriva
del movimiento. Se reprodujo ese orden de tiempos a nivel de reglas C#.

Recepción y consumo usan ahora el mismo reloj de tiempo real del Host. Se conserva
la caducidad real de 0,5 s y se protege la pulsación ante una lectura anterior
a la recepción. F3 permite comparar velocidad del Host, velocidad visible medida
en la réplica, parámetro de mezcla, multiplicador del Animator, edad de las
entradas en el Host, tiempo de fotograma y RTT en el cliente. Los clips, la cadencia
del Animator y la interpolación de `NetworkTransform` se mantienen.

### Suelo verde y transición a cero PV

Estos cuatro GameObjects raíz de `Nivel3_3D` comparten el material emisivo
`Gameplay_ZonaPeligro`. Están en capa Default, sin tag especial, con malla visual,
un único BoxCollider que es trigger y un componente `ZonaPeligro`.

| GameObject | Centro visual X, Z en metros | Modo serializado |
| --- | --- | --- |
| `ZonaPeligro` | 14,99 · −8,45 | 20 PV/s, instantánea desactivada |
| `ZonaPeligro (1)` | 4,10 · 4,99 | 20 PV/s, instantánea desactivada |
| `ZonaPeligro (2)` | −3,36 · −7,12 | 20 PV/s, instantánea desactivada |
| `ZonaPeligro_2` | −12,54 · 5,15 | 20 PV/s, instantánea desactivada |

El trigger se extiende 4 m en vertical, principalmente por debajo de la malla
verde. Las franjas de los cuatro colliders están separadas en X incluso usando
una cápsula de 0,90 m de diámetro. En individual, `ZonaPeligro.Update` aplica
20 PV por segundo de exposición, y solo aplica la vida actual de un golpe si
`eliminarAlInstante` está habilitado. En online, el paso normal cuesta
`20 × 0,02 = 0,4 PV`. El límite de 0,05 s del motor permite hasta 1 PV por
paso para una zona. El Guardián y el cristal tienen sus propias fuentes.
El guardado y el temporizador individual no participan en este camino.

La escena auditada no explica un salto de 100 a cero en un solo contacto.
Los registros de la partida anterior no indican qué aplicación produjo la
eliminación, por lo que su origen histórico sigue pendiente. La consulta conserva
la máscara por collider y además acepta una muestra por zona, avatar y paso.
Así una segunda lectura del mismo contacto no vuelve a cobrar ese intervalo,
y las fuentes legítimas siguen teniendo su efecto. Se mantienen las cantidades
originales, incluida la rama de eliminación instantánea si se configura en una zona.

Con **F3 abierto en el Host**, **F4** alterna la traza de daño. Al activarla imprime
la configuración de las zonas cargadas y cada aplicación, con objeto, tipo,
PV antes y después, daño calculado, exposición, duración y número de aplicación
dentro del paso. El Host registra siempre la fuente letal con `[4Die Daño]`.
El cliente registra su transición recibida a cero bajo `[4Die PV réplica]`.
Cerrar F3 apaga la traza detallada. Para comparar fluidez, prueba con la traza apagada.

1. Genera una build nueva y usa la versión corregida en ambos procesos. El
   **protocolo sigue en 6**. El arreglo del reloj y el daño se ejecuta en el Host.
2. En suelo seguro, camina, corre y salta con el cliente. Compara ambos F3.
   Si bajan la velocidad del Host y la visible, revisa entrada, edad y caducidades.
   Si se mantiene la velocidad del Host pero la réplica se entrecorta, compara
   velocidad visible, tiempo de fotograma y RTT. Repite cambiando quién aloja.
3. Con 100 PV y el Guardián lejos, enciende F4 en el Host y roza por separado las
   zonas verdes. El primer paso de 0,02 s debe dejar 99,6 PV. Un segundo continuo
   debe dejar unos 80 PV. Confirma que el otro avatar conserva 100.
4. Mantente en la zona hasta cero y compara la última línea del Host con la
   notificación de réplica del cliente. Si vuelve a ocurrir en un solo contacto,
   compara el objeto y el tipo de la línea letal con `[4Die Zona]`.
5. Ejecuta **4Die → Multiplayer → Probar contactos de daño y vendajes (Play Mode)**.
   Verifica también cristal, Guardián, colisiones, cámara y modo individual.

## Etapa 2.6: Guardián cooperativo en Nivel3_3D

La escena contiene un Guardián con `EnemigoGuardianIA`, `PercepcionEnemigo`,
`AnimadorGuardian` y un `CharacterController`. El modo individual localiza un único
`Laberinto3DController` y aplica daño a través de él. La máquina de estados original
patrulla, investiga pasos o impactos, persigue al detectar por visión y se detiene
para atacar. Si pierde la visión, investiga la última posición vista y, si no
encuentra nuevas pistas, vuelve a patrullar tras la búsqueda.

La visión de la escena usa 12 m y 110° con un rayo bloqueado por geometría. El oído
usa la velocidad horizontal real y oye a través de paredes. En esta escena el radio
es de 5 m al caminar y 8 m al correr (desde 3 m/s; umbral mínimo de ruido de 0,5 m/s).
Los impactos contra cristal conservan el radio de 9 m del controlador del laberinto.
El ataque entra a 1,6 m, mantiene la histéresis de 1,25× y comprueba el alcance
de impacto de 1,3×. El original configura 15 PV, 0,5 s de preparación y una cadencia
de 1,2 s mientras sigue atacando.

El Host activa el Guardián de la escena y le entrega la rejilla existente y un
contexto de objetivos online. Los clientes mantienen desactivada su IA, cápsula,
percepción autónoma y rejilla. `CoopGuardianState.prefab` es un objeto sin modelo ni
IA que sincroniza pose mediante `NetworkTransform` de servidor. La representación
de cada cliente usa su modelo y Animator originales. La captura de estado añade la
fase, velocidad cuantizada, objetivo, secuencia de ataque y recuento de aciertos.
Solo cambia al cambiar sus datos. El tiempo de los clips puede variar ligeramente
por latencia e interpolación.

### Selección, navegación y daño

- Solo se consideran avatares vivos y registrados como `PlayerObject` de un cliente
  conectado. Se conserva un objetivo visible al perseguir o atacar. Al adquirir o
  sustituir objetivo se elige el visible más cercano, con desempate por ID de NGO.
  Los pasos audibles sirven para investigar y prevalece un impacto reciente en
  cristal que el Host haya oído. Los cuerpos eliminados no tapan la visión; conservan
  su cápsula física de 2.5 y pueden obstruir momentáneamente un pasillo.
- Se conserva A* en la rejilla de 0,5 m, con suelo, obstáculos y diagonales sin
  cortar esquinas. La escena no usa `NavMeshAgent` ni NavMesh horneado. En online la
  rejilla usa el radio 0,40 m y la altura 2 m de la cápsula en vez de los valores
  originales de rejilla (0,35 m y 1,6 m), y restringe desniveles a su escalón de
  0,30 m. Ante bloqueo vuelve a planificar desde el cuerpo y puede retomar patrulla
  o búsqueda. Si falla una persecución, deja temporalmente de elegir a ese objetivo
  durante los 3 s de búsqueda originales. Los sectores separados por huecos y las
  plataformas estáticas de 2.5 pueden quedar fuera de una ruta.
- Cada preparación queda ligada a un objetivo. Si cambia o queda inválido, el
  golpe pendiente no se transfiere. Para resolver el daño se valida objetivo vivo,
  conexión, visión y alcance en el Host, y se consume un intento por preparación.
  El daño se aplica mediante `CoopAvatarHealth`. Los clientes no envían eventos de
  ataque ni el Animator aplica daño.
- Se reutilizan `GuardianAnimator.controller`, la locomoción `Idle`, `Walk_N`,
  `GuardianCorrer` y el ataque `GuardianAtacar` de los FBX existentes. El disparador
  se reproduce al cambiar la secuencia. El ritmo usa el segundo de impacto original
  (0,78 s) dividido por la preparación del golpe. F3 muestra fase, ID, distancia al
  objetivo, golpes iniciados y daño efectivo del último acierto.

**Protocolo 6. Genera una build Windows nueva.** El estado de Guardián se registra
antes de conectar y se despawnea con el nivel. Otra sala crea su propio estado.
La escena, los clips del Guardián y la animación de jugadores de 2.4 se conservan.

### Verificación

1. Desde Play Mode, en el menú sin sala, ejecuta **4Die → Multiplayer → Probar visión
   y ruta del Guardián (Play Mode)**. Comprueba cono, oclusión, ruta alrededor de pared
   y rechazo de un desnivel no caminable en geometría de prueba. El validador C#
   comprueba aparte la selección y las reglas del golpe sin Unity ni Relay.
2. Crea una sala desde Editor y únete desde la build. Tras cargar el nivel, ejecuta
   **4Die → Multiplayer → Validar Guardián conectado (Play Mode)**. Abre F3 en ambos.
   Deja primero al Host y después al cliente a la vista del Guardián. Alterna pasos
   y carrera detrás de una pared y comprueba la reacción a un cristal.
3. Acerca un segundo participante. El Guardián conserva el objetivo visible. Haz que
   el primero se esconda y que el otro permanezca a la vista. Comprueba el cambio.
   Recorre esquinas y estrechamientos para observar replanteo, pérdida de visión y
   retorno a patrulla. Comprueba que los dos procesos ven al mismo Guardián.
4. Deja que el Host y luego el cliente reciban un golpe separado. Debe restar 15 PV
   solo al objetivo, salvo que le queden menos PV. Esquiva otro durante la preparación
   o haz que se cambie de objetivo. El golpe pendiente no debe dañar al nuevo objetivo.
5. Elimina al objetivo o desconéctalo mientras lo persigue. Debe seleccionar a otro
   jugador válido o volver a patrullar. Repite con 3–4 jugadores y modelos repetidos.
   Para probar reconexión, sal y entra en una nueva sala. El flujo actual no admite
   reingreso a una partida ya iniciada.
6. Verifica salud, vendajes, colisiones, movimiento y animaciones de los avatares y
   regresa a individual para comprobar patrullaje, ataque y guardado originales.
   La prueba de Editor valida la estructura. Solo la partida Editor + build confirma
   los objetivos, golpes, poses y daños recibidos por Relay.

## Etapa 2.5: salud y entorno cooperativo en Nivel3_3D

La salud de cada avatar empieza completa con el máximo de un `PlayerState` nuevo
(100 PV). El componente `CoopAvatarHealth` replica máximo y valor actual juntos
en una `NetworkVariable<CoopVitals>` de escritura exclusiva del servidor. Cero PV
significa eliminado. El Host conserva ese avatar en la partida y cancela su entrada
y su salto pendiente. La gravedad y la cámara siguen disponibles. Desconectarse
retira el objeto por el flujo existente de NGO y aparece por separado en el HUD.
Otra sala crea objetos nuevos con vida completa.

### Auditoría y alcance

| Sistema original | Fuente en el proyecto y en la escena | Comportamiento cooperativo |
| --- | --- | --- |
| Salud y HUD | `PlayState.cs`, `Laberinto3DController` y `MutualManagerHUD`. El HUD individual enlaza al jugador persistente y puede simular daño de rivales. | HUD compacto por ID y personaje con PV de NGO. F3 abre los detalles técnicos a la derecha. |
| Cristales | 83 paredes sólidas con `CristalPeligro`. La escena configura 12 PV de impacto, 15 PV/s y factor de velocidad 0,45. El script conserva 0,15 s de contacto. | El Host registra los choques de la cápsula durante su propio `Move`. Varios callbacks del mismo paso cuentan como un contacto. El impacto se aplica una vez por encuentro y el daño continuo conserva la ventana original. |
| Zonas tóxicas | Cuatro `ZonaPeligro` con `BoxCollider` trigger, 20 PV/s y `eliminarAlInstante` apagado. El script individual solo guarda un jugador dentro. | La consulta del Host comprueba la cápsula de cada avatar por separado al terminar su paso. Solo aplica el daño de los volúmenes encontrados en esa escena. |
| Vendajes | Cuatro `ColeccionableCura` con `SphereCollider` trigger. Cada uno cura hasta 20 PV, limitado al máximo. En individual se consume incluso si el jugador está a vida completa. | Se conserva esa regla. En coincidencia, lo recoge el primer avatar vivo procesado por el Host. La máscara de consumo se replica en un objeto de la escena y sobrevive a la salida de quien lo tomó. Se usan las posiciones originales de los triggers, con giro y flotación pausados. |
| Plataformas | Tres `PlataformaMovil` tienen un `BoxCollider` sólido y un recorrido de 5,6 m, con velocidades 2/3/3 m/s y pausas 1/0,5/0,5 s. Su `Update` mueve el `Rigidbody` cinemático y también llama a `Move` de los pasajeros. | Quedan estáticas y sólidas en ambos procesos. Para activarlas hay que coordinar un paso de movimiento de plataforma en el reloj del Host, replicar su pose y aplicar su delta a los pasajeros dentro del paso físico de cada avatar. El arrastre debe separarse del contacto de cristal provocado por el jugador. |
| Derrota, progreso y guardado | `Laberinto3DController` a cero dispara `Die`, `OnJugadorEliminado` y vuelve al menú tras 2 s. `GameSessionManager.AlEliminarJugador` invalida `4die_save.json`. La meta solicita ruleta y `RegistrarVictoriaYGuardar` escribe progreso. El temporizador individual de 120 s también puede eliminar al jugador. | La eliminación online se limita al avatar y al HUD, sin emitir esos eventos. Temporizador, derrota colectiva, reaparición, meta, ruleta y continuación quedan para la lógica de partida posterior. |

`CoopStageOnePreview` sigue aislando el jugador, HUD y controladores individuales,
así como el Guardián, su percepción y navegación, y los scripts originales del entorno.
Se leen las referencias de daño y recuperación antes de desactivarlos. El Host reconoce
las zonas y vendajes por sus colliders reales, sin necesitar un evento de contacto de red.
El objeto de vendajes registra el orden de jerarquía de la escena al cargar. Ambos procesos
deben usar la misma escena y build. La física del motor, la capa CoopAvatar y el controlador
de animación de 2.4 conservan sus configuraciones. Esta etapa no incorpora `Die` o la
reacción `Danio` al Animator cooperativo.

**Protocolo 5. Genera una build Windows nueva.** Se añadió la salud al prefab del jugador
y un prefab de estado de vendajes registrado antes de conectar.

1. Desde `MenuScene`, inicia Play y ejecuta **4Die → Multiplayer → Probar contactos de
   daño y vendajes (Play Mode)**. La prueba usa la consulta de cápsula de producción
   en un nivel temporal con volúmenes de prueba.
2. Inicia una sala por Relay con Editor y build nueva. Comprueba ambos HUD con dos
   personajes iguales y luego con personajes distintos. Entra con uno en una zona
   tóxica durante un segundo. Debe perder unos 20 PV en ambos procesos y el otro
   debe conservar su salud. Repite con ambos dentro de la misma zona y con el
   cliente como único afectado.
3. Presiona contra un cristal. Comprueba un solo impacto al comenzar, seguido de
   daño continuo y fricción. Sepárate más de 0,15 s y vuelve a tocarlo. Comprueba que
   el daño continuo cesa al separarte y que el nuevo impacto sí se cuenta.
4. Tras perder más de 20 PV, recoge un vendaje. Confirma que solo cura al receptor y
   desaparece en ambas pantallas. Disputa el mismo vendaje entre dos avatares y
   desconecta después a quien lo tomó. Debe haber un solo consumo y el objeto
   debe seguir oculto. Prueba también el tope de vida.
5. Deja a uno llegar a cero. Su control se detiene, conserva su cámara, y el otro
   participante sigue jugando. Distingue la eliminación de la posterior desconexión.
   Sal y crea otra sala con PV completos y vendajes disponibles. Si hay 3–4 jugadores,
   repite con daño y recuperación simultáneos.
6. Comprueba marcha, salto y deslizamiento con vida, animaciones de 2.4 cuando
   estén visualmente validadas, y que las plataformas se vean en la misma posición.
   Compara el archivo individual antes y después de jugar online y usa Continuar para
   verificar progreso, salud y comportamiento originales.

El validador C# comprueba las reglas de salud, la ventana de choque, los límites de
curación y el consumo único. La prueba física comprueba selección de colliders,
no la entrega de estado por Relay. Solo la partida entre procesos verifica la
replicación de PV, la eliminación, el consumo y la limpieza end-to-end.

## Etapa 2.4: animaciones cooperativas en Nivel3_3D

El avatar activa el modelo elegido en el lobby y usa el Animator de ese modelo con
su Avatar Humanoid. Los tres FBX originales se importan como Humanoid con Avatar
propio. Cada instancia conserva su estado, incluso al repetir personaje. El controlador
del modo individual sigue en su ruta original. Los pasos de las etapas anteriores
describen sus respectivas versiones del proyecto.

| Acción | Recurso reutilizado |
| --- | --- |
| Reposo | `Idle` de `Stand--Idle.anim.fbx` de Starter Assets |
| Caminar | `CaminarAsustadoAlFrente.anim` |
| Correr | `CorrerAsustado` de `correrAsustado.fbx` |
| Despegue | `JumpStart` de `Jump--Jump.anim.fbx` |
| Aire y caída | `InAir` de `Jump--InAir.anim.fbx` |
| Aterrizaje | `JumpLand`, `Walk_N_Land` y `Run_N_Land`, mezclados según la velocidad al aterrizar |

`JugadorLaberinto.controller` y `StarterAssetsThirdPerson.controller` tienen un estado
`Fly` con el GUID de clip `d3b2083e086810047ab04d540db8afbc`, sin un asset correspondiente
en el proyecto. Las transiciones hacia él también hacen referencia a `Flying`.
El controlador cooperativo solo contiene locomoción, despegue, aire y aterrizaje.
Usa los clips Humanoid y las cadencias de locomoción del controlador del laberinto.
El clip `model@Idle.fbx` se importa como Generic. Se reutiliza el reposo Humanoid
que ya eligió el controlador del laberinto.

El Host mide la velocidad horizontal **después** de `CharacterController.Move` y
observa el impulso confirmado y el contacto con suelo caminable. Cada avatar publica
una `NetworkVariable<ushort>` que puede escribir el servidor. La muestra incluye
la fase y la velocidad en pasos de 0,05 m/s. El Animator suaviza la velocidad y
solo cambia de estado al cambiar la fase, sin reiniciar continuamente el ciclo
al acelerar o detenerse. Cada proceso reproduce los clips a partir de esos datos.
Las posturas pueden variar ligeramente de fotograma según latencia e interpolación.

`NetworkAnimator` en modo servidor podría replicar parámetros, estados y transiciones
del Animator. Para este controlador basta la muestra calculada a partir de la física.
Cada Animator figura en la capa visual y mantiene root motion y eventos desactivados.
`NetworkTransform` sigue replicando la posición y rotación del avatar desde el Host.

**Genera una build Windows nueva. El protocolo de esta etapa es 4** porque el
formato de `CoopLevelAvatar` ahora incluye la variable de animación.

1. Fuera de Play Mode, ejecuta **4Die → Multiplayer → Probar animaciones de los tres
   personajes**. Comprueba la importación de los ocho clips, el enlace de huesos en
   los tres rigs, las transiciones, el ciclo al acelerar y dos instancias de Judy.
   La prueba crea una escena de vista previa y no guarda escenas.
2. Abre Editor y la build nueva. Crea la sala, elige modelos distintos e inicia.
   Alterna reposo, WASD y Shift con cada propietario. Ambos procesos deben ver
   la misma acción para el mismo ID. Con F3 se puede comparar fase y velocidad por avatar.
3. Corre de frente contra una pared. Al quedar bloqueado, el avatar debe volver a
   reposo. Al deslizarse junto a una pared la mezcla debe reflejar la velocidad
   efectiva. Cruza otro avatar y comprueba que las colisiones siguen como en 2.3.
4. Salta quieto, andando y corriendo, y cae desde un desnivel sin pulsar Espacio.
   Comprueba el paso de despegue a aire y el aterrizaje. Prueba un salto bajo techo.
   La animación no debe detener el movimiento ni desplazar la cápsula.
5. Repite con Alberto, Judy, Andrés y modelos repetidos. Si hay 3–4 participantes,
   prueba acciones simultáneas. Desconecta un jugador en marcha, vuelve a crear
   una sala y confirma que el modo individual conserva sus animaciones.

`python Tools/validate_coop_stage1.py` comprueba C# y las reglas de la muestra
sin ejecutar Animator ni Relay. La acción de Editor comprueba el retargeting en
Unity. La prueba Editor + build verifica el resultado entre procesos conectados.

## Etapa 2.3: colisiones cooperativas en Nivel3_3D

En la etapa 2.2 el Host ya desplazaba todas las cápsulas con `CharacterController.Move`
a pasos de 0,02 s. Los clientes recibían XYZ y rotación Y de un `NetworkTransform` con
autoridad de servidor e interpolación. El prefab usaba `Default` y la matriz 3D permitía
todos los pares. Una prueba física con esa configuración reprodujo el bloqueo frontal
entre dos avatares. En un plano de 60°, Unity devolvió `Below` y `isGrounded` pese al
límite de pendiente de 45°. El sondeo de proximidad también podía restablecer la
velocidad de caída antes del contacto.

La escena serializa 83 `MeshCollider` sólidos de pared con etiqueta `CristalPeligro`,
un `MeshCollider` sólido de suelo y tres plataformas con `BoxCollider`. Los sólidos
del laberinto están en `Default`. También hay disparadores de meta, peligro y vendajes,
además del controlador individual y el del Guardián. El conteo corresponde a
los colliders declarados directamente en la escena. Las pruebas de escalones y pendientes
usan geometría de prueba. Las plataformas
del nivel permanecen estáticas durante la sesión, con el comportamiento de plataforma desactivado.

El prefab conserva **altura 2 m, radio 0,45 m, centro Y 1 m, pendiente máxima 45°,
escalón 0,30 m, skin width 0,04 m y desplazamiento mínimo 0**. El código usa el escalón
automático cuando hay apoyo válido y el avatar no está ascendiendo. Distingue entre
un suelo cercano que permite preparar el salto y un aterrizaje que puede frenar la caída.
El aterrizaje necesita `Below` y una superficie con normal caminable. `Above` corta la subida.
Los disparadores se excluyen del sondeo de suelo.

Solo la raíz de `CoopLevelAvatar.prefab` usa la capa **30, CoopAvatar**. En
**Project Settings → Physics → Layer Collision Matrix**, el par CoopAvatar–CoopAvatar
está desactivado y CoopAvatar–Default sigue habilitado. El resto de la matriz se conserva.
Los avatares todavía aparecen separados, pueden cruzarse durante la partida y no sirven
de suelo unos a otros. Si el equipo decide bloquear el paso entre jugadores, debe
reactivar ese par y ajustar `HasCollisionSetup` y la prueba de cruce. La exclusión del
sondeo de suelo es independiente de esa decisión.

El Host ejecuta la física y la limpieza de objetos sigue ligada al despawn de NGO.
Las réplicas conservan la cápsula desactivada. La interpolación representa los puntos
enviados por el Host y puede recortar visualmente una esquina entre muestras. La llegada
a una posición estable se debe verificar en ambos procesos. El protocolo sigue siendo 3.

### Verificación de 2.3

1. Inicia Play desde el menú y ejecuta **4Die → Multiplayer → Probar colisiones en escena
   temporal (Play Mode)**. La prueba
   usa el código físico del juego y la configuración de la cápsula. Cubre paredes finas,
   avance paralelo y diagonal, salida de esquinas, cruce, apoyo, escalones, pendientes,
   techo y caída. `python Tools/validate_coop_stage1.py` cubre la compilación C# y las
   reglas sin motor, incluida la diferencia entre proximidad y contacto de aterrizaje.
2. Genera una build Windows actualizada. Crea la sala en Editor y únete desde la build.
   Usa dos equipos para comprobar movimiento simultáneo y prueba Relay desde otra red
   para observar el comportamiento con mayor latencia.
3. Con ambos avatares, corre de frente contra la misma pared, deslízate en paralelo,
   mantén una diagonal hasta la esquina y retrocede. Compara posiciones con F3 al
   detenerte. En el Host, F3 muestra `Sides` al chocar con la pared. Un recorte visual
   breve puede desaparecer al llegar el estado estable.
   Un avatar que permanece en el otro lado de una pared es un fallo.
4. Cruza en sentidos opuestos dentro de un pasillo y repite con los tres modelos,
   personajes repetidos y 3–4 jugadores si están disponibles. Después de cruzar, ambos
   deben seguir detenidos por la pared. Prueba salto bajo techo, aterrizaje desde un
   desnivel y superficies caminables del nivel. Usa la prueba temporal para geometría
   que no esté accesible en el tramo actual.
5. Desconecta a un cliente en marcha, comprueba el roster y el despawn, y comprueba
   otra partida tras salir y crear una nueva sala. Ejecuta la validación de movimiento
   y cámaras durante la sesión. Regresa a individual y comprueba sus colisiones y guardado.

Antes de avanzar a 2.4, confirma en Relay los contactos y cruces, la estabilidad en
esquinas y bajo latencia, el aterrizaje, el despawn y el modo individual. Estas pruebas
no cubren plataformas en movimiento, animaciones ni mecánicas de daño o progresión.

## Etapa 2.2: movimiento con autoridad del host y cámara local

La etapa 2.1 fue validada por el usuario con dos procesos, aparición y desconexión correctas.
La entrega actual reutiliza sus avatares, selección, spawn, Sessions, Relay y NetworkManager.
Añade únicamente desplazamiento, rotación, salto, gravedad, colisiones y vista local.
Los personajes conservan una pose fija. La sincronización de animaciones queda pendiente.
IA, daño, vendajes, plataformas móviles, ruleta, condena y victoria siguen desactivados.

### Comprobar el salto y el HUD en Nivel3_3D

El HUD compacto muestra participantes, conexión e identidad local. Pulsa **F3** para
abrir el roster con los ID de cliente y objeto, las posiciones y el diagnóstico de salto.
El Host ve las solicitudes consumidas y los impulsos de cada avatar. Cada propietario ve
cuántas veces su proceso detectó Espacio. El último impulso muestra el desplazamiento
vertical del primer paso y los contactos devueltos por `CharacterController.Move`.

Espacio se registra mediante una acción de Input System mientras el avatar local tiene
el control. El contador de pulsaciones se conserva entre envíos, incluso si se suelta
la tecla antes del siguiente paquete. La detección del suelo y el impulso siguen en el Host
con los mismos parámetros. Genera una build actualizada para probar la corrección en
ambos procesos. El protocolo sigue siendo 3.

En una prueba batch con la versión instalada de Input System, pulsar y soltar antes de
la primera lectura podía perder la pulsación. La acción registró un toque y no lo repitió
al mantener Espacio. En una copia temporal de la geometría del nivel, una orden válida
produjo 1,14 m de subida desde cada uno de los cuatro puntos de aparición probados.
La prueba con ambos procesos conectados sigue pendiente para confirmar el caso original.

1. Inicia una sala con Editor y build. Captura el cursor y prueba Espacio con el Host y
   con el cliente, con un toque breve y manteniendo la tecla, en el spawn y al caminar.
2. Abre F3 en los dos procesos. Una pulsación en el cliente debe incrementar su contador
   local y aparecer bajo su avatar en el Host. Sobre suelo libre, debe haber impulso y
   desplazamiento vertical positivo. Comprueba que ambos procesos vean subir al avatar.
3. Mantén Espacio hasta aterrizar. El avatar debe esperar otra pulsación para volver a
   saltar. Prueba Esc y la recaptura del cursor. Comprueba que F3 funcione con el cursor
   capturado, que su contenido se actualice al desconectar a alguien y que el panel se
   lea en 1280×720, 1920×1080 y una ventana estrecha.

### Autoridad y entrada

- `CoopOnlineMotor` lee WASD, Shift y Espacio solamente cuando `IsOwner && IsClient`.
  No hay PlayerInput compartido ni referencias de movimiento a Camera.main.
- El prefab referencia el componente original de `PlayerArmature.prefab` de Starter Assets
  únicamente para leer sus parámetros: velocidades, aceleración, giro, salto, gravedad,
  coyote time, buffer, recorte de salto y multiplicador de caída. No se instancia ese
  controlador, no se copia íntegro y no se modifica su código. Se adapta el movimiento
  a un paso fijo del servidor; la respuesta debe comprobarse en Unity.
- El propietario envía entrada a 30 Hz mediante RPC no fiable. Incluye ejes, yaw de su
  vista, salto mantenido, contador de pulsaciones, secuencia y estado de captura. No envía
  posición, velocidad, tiempo de simulación ni estado de suelo.
- NGO restringe el RPC con `InvokePermission = RpcInvokePermission.Owner`; el servidor
  vuelve a comprobar `SenderClientId == OwnerClientId`. `CoopInputGate` es independiente
  por avatar y rechaza valores no finitos/fuera de rango, repeticiones, secuencias antiguas
  y saltos de contador inválidos. Normaliza diagonales y admite hasta 60 paquetes/s.
- Un contador de salto repetido en paquetes sucesivos conserva una pulsación aunque se
  pierda un paquete; se consume una sola vez. La capacidad de saltar se decide en el host.
- A los 0.5 s sin entrada válida se detiene el movimiento horizontal; la gravedad continúa.
  Esc o perder foco envían un estado neutral y cancelan saltos pendientes. Recapturar el
  cursor no reproduce una pulsación cancelada. No se pausa la simulación del grupo.

### Cápsulas y sincronización

El prefab existente añade un CharacterController de radio 0.45, altura 2, centro Y=1,
skin width 0.04 y escalón 0.3, compatible con el volumen reservado durante la aparición.
Solo el host activa las cápsulas y llama `Move` en FixedUpdate para todos los participantes.
Los clientes mantienen los controladores desactivados y reciben los resultados del host.
El movimiento conserva información de su desplazamiento real tras una colisión para no
arrastrar velocidad ficticia contra paredes. El salto incluye suelo, coyote time, buffer,
altura variable al soltar Espacio, contacto con techo y velocidad terminal.

`NetworkTransform` usa `AuthorityModes.Server`, sincroniza XYZ y rotación Y e interpola
en clientes. El host también simula a los jugadores remotos, independientemente de su foco
o de la cámara que esté utilizando. Los clientes ven su propio avatar a partir del resultado
del servidor: esta entrega no añade predicción ni reconciliación del movimiento.
Además, el servidor configura `OnClientRequestChange` para conservar su transformación
actual: NGO 2.13.3 incluye un RPC SetState para propietarios incluso en modo Server,
y esta entrega no permite usarlo para mover el avatar enviando posiciones directamente.

Se conserva la validación de espacio, apoyo y separación durante la aparición inicial.
Después se valida identidad/cantidad/selección, sin exigir apoyo en el suelo ni la separación
inicial mientras alguien salta o se aproxima a otro. Las consultas iniciales ignoran las
cápsulas de los propios avatares; las colisiones durante el movimiento sí las simula el host.

### Cámaras y ciclo de vida

`CoopLocalCamera` se crea únicamente para el propietario. Copia ajustes básicos de la cámara
de la escena y sigue su propio avatar con órbita de ratón y consulta de obstáculos. Desactiva
las cámaras de render originales del nivel y los AudioListener previos mientras está activa;
la cámara cooperativa aporta el único AudioListener habilitado. Los proxies no crean vistas.
No se añade CinemachineBrain a la cámara nueva ni se modifica la configuración de Cinemachine.

La sensibilidad reutiliza la opción local existente. Esc libera el cursor; clic fuera del
panel lo captura de nuevo. Los clics sobre UI se comprueban mediante raycast de EventSystem.
Al desaparecer el avatar local, se libera el cursor y la cámara conserva su última vista
para el fundido de salida. Se destruye al descargar el nivel y restaura las referencias
previas que todavía existan. No persiste una cámara cooperativa en el menú o en el modo solo.
NGO ya activa `Application.runInBackground` en ejecución; no se cambia PlayerSettings.

El jugador individual original sigue inactivo. El motor no emite GameEvents de daño,
eliminación, victoria o guardado ni escribe PlayerPrefs. No hay cambios en las escenas,
controladores originales, materiales, paquetes ni configuración Cloud.

**Protocolo NGO: 3. Es obligatorio crear una build nueva.** La build de 2.1 carece de los
nuevos comportamientos y RPC del prefab aunque conserve su GUID.

### Archivos de la etapa 2.2

- Nuevos: `Multiplayer/Runtime/CoopOnlineMotor.cs`, `CoopLocalCamera.cs`,
  `CoopMovementRules.cs`, sus `.meta` y `Tests/CoopMovementChecks.cs`.
- Adaptados: `CoopLevelAvatar.cs`, `CoopLevelSpawnCoordinator.cs`, `CoopSpawnPlacement.cs`,
  `CoopStageOnePreview.cs`, `CoopSessionMenu.cs` y `Resources/CoopLevelAvatar.prefab`.
  Se mantienen los GUID, modelos y overrides de materiales existentes del prefab.
- Verificación/documentación: `CoopNetworkLifecycleChecks.cs`, `Tests/CoopLobbyStateChecks.cs`,
  `Tools/validate_coop_stage1.py`, esta guía y README.

### Pruebas automatizadas y pruebas reales pendientes

`python Tools/validate_coop_stage1.py` compila runtime y Editor contra las DLL instaladas
y ejecuta 26 comprobaciones del lobby, 251 de aparición y 120 de propiedad de entrada,
aislamiento entre jugadores, límites/frecuencia, secuencias, pérdida/duplicación, caducidad,
neutralización de controles y cálculo de salto/gravedad. Estas pruebas no ejecutan transporte,
ILPP, CharacterController, renderizado ni las consultas físicas de Unity.

La nueva acción `4Die > Multiplayer > Validar movimiento y cámaras (Play Mode)` comprueba
el roster, PlayerObjects, motor listo, cápsulas activas solo en servidor, autoridad de
NetworkTransform, una vista local, una cámara del nivel, un AudioListener, un NetworkManager
y el jugador individual inactivo. Puede ejecutarse durante un salto y tras una desconexión.
Es una comprobación de estado; no reemplaza las pruebas de movimiento y colisión.

1. Esperar la importación y compilación en Unity 6000.6.9f1; revisar que el prefab conserve
   los tres modelos y tenga motor, cápsula, NetworkTransform de servidor y referencia al
   componente de Starter Assets. Generar un ejecutable nuevo desde MenuScene.
2. Crear sala desde Editor y entrar desde la build usando las identidades distintas que
   ya funcionaron en 2.1. Elegir modelos diferentes, marcar Listo y cargar desde el host.
3. Mover con WASD, correr con Shift, girar con ratón y saltar con Espacio. Confirmar en ambas
   pantallas que cada proceso controla únicamente a su propietario y ve al otro moverse.
   Mantener y soltar Espacio para contrastar altura; chocar con paredes y aterrizar.
4. Para movimiento simultáneo utilizar dos equipos con entradas independientes. En una
   sola computadora, alternar Editor/build para comprobar controles y recepción: el avatar
   de la ventana sin foco se detiene por diseño y el host sigue simulando al cliente remoto.
5. Ejecutar el menú de validación de movimiento. Inspeccionar un solo AudioListener activo
   en cada proceso, una sola vista local y las cápsulas: todas activas en host, desactivadas
   en cliente. Girar la cámara de A no debe girar la de B. Probar Esc, clic de UI y recaptura.
6. Desconectar un cliente mientras camina o salta. El host debe retirar su objeto y continuar,
   conservando cámara propia, roster y un único NetworkManager. Salir del host, crear otra
   sala y repetir; comprobar ausencia de PlayerObjects, cámaras o entradas anteriores.
7. Repetir con Alberto, Judy, Andrés, modelos repetidos y 3–4 participantes. Probar Relay
   entre redes distintas. Valorar latencia, interpolación y contacto entre cápsulas.
8. Volver al menú y probar individual/Continuar. Comparar selección y `4die_save.json`;
   verificar cámaras y cursor del modo individual y que el online no modifique su progreso.

### Límites de la etapa 2.2

Los avatares se desplazan en pose fija, con colisiones resueltas en el host. Se puede notar
retardo de RTT/interpolación en el propietario remoto; no se incluye predicción. No hay
reconexión, entrada tardía, migración de host ni reglas de caída/eliminación; caer fuera del
suelo no activa una mecánica de muerte o victoria. Plataformas y Guardián permanecen quietos.

Antes de sincronizar animaciones, verificar en Unity movimiento simultáneo de 2–4 jugadores,
propiedad correcta, velocidad diagonal limitada, salto/gravedad/colisiones, cámaras sin
interferencia, desconexión y nueva sala, modelos repetidos, un NetworkManager/PlayerObject
por propietario y guardado individual intacto. Las pruebas automatizadas y compilación no
constituyen una ejecución real de estas pruebas de Unity.

## Referencia verificada de la etapa 2.1

Las instrucciones siguientes describen la entrega anterior estática; para probar el estado
actual deben seguirse primero las instrucciones de 2.2.

## Etapa 2.1: aparición estática en Nivel3_3D

Esta entrega añade únicamente avatares de red después de la transición sincronizada.
No modifica `Nivel3_3D.unity`, escenas, materiales, modelos, paquetes ni configuración Cloud.
El jugador individual se desactiva en ejecución antes de `Start`; los componentes de IA,
daño, plataformas, HUD individual y reglas de victoria siguen desactivados. Las cámaras
existentes de la escena se conservan. No hay movimiento ni animaciones sincronizadas.

### Flujo y recursos

- `CoopLevelAvatar` registra `Resources/CoopLevelAvatar.prefab` en NGO **antes** de que
  Sessions inicie la conexión. El registro es idempotente y se conserva al crear otra sala.
  `PlayerPrefab` sigue vacío y la aprobación no crea jugadores automáticos.
- El prefab reside en `Assets/_Project/Multiplayer/Resources/CoopLevelAvatar.prefab`.
  Contiene tres instancias de los FBX originales y sus overrides de materiales del nivel.
  No copia controladores de gameplay. Una `NetworkVariable<int>` de escritura exclusiva
  del servidor identifica al personaje. Solo se activa el modelo seleccionado; el Animator
  toma una pose de reposo y queda desactivado. No se añade NetworkAnimator ni NetworkTransform:
  NGO transmite la posición y rotación iniciales mediante `NetworkObject.SynchronizeTransform`.
- `CoopLevelSpawnCoordinator` espera `LevelReady`. Solo el servidor instancia una vez
  y llama `SpawnAsPlayerObject(clientId, destroyWithScene: true)` por participante.
  Comprueba clientes conectados, Listo, selección, PlayerObjects previos y resultado final.
- `CoopSpawnPlacement` parte del `puntoSpawn` serializado del jugador individual. Busca
  suelo casi horizontal, espacio para una cápsula de radio 0.45 m y altura 2 m, separación
  mínima 1.1 m y recorridos libres entre posiciones. Excluye plataformas y triggers y limita
  la búsqueda al área de las paredes y a 10 m por eje alrededor del punto original.
  No usa coordenadas del prototipo ni sitios fuera del suelo de esta escena.
  La cápsula es una consulta de espacio: los avatares todavía no tienen motor ni collider activo.
- Si faltan referencias o posiciones para todos, se revierte cualquier aparición parcial
  y el host cierra la sala con un motivo visible. No se utiliza un spawn inseguro alternativo.
- `CoopSessionMenu` distingue `Starting` de `Playing` (nivel cargado). Una salida durante
  la carga aborta; una salida posterior retira su avatar y actualiza el roster. Se puede
  quedar solo el host sin reiniciar ni crear reemplazos. La sala continúa bloqueada a nuevas
  entradas. Salir del host mantiene el comportamiento anterior: cierre de toda la sala.
- El protocolo NGO pasa a 2. Editor y build deben corresponder a esta entrega; una build
  anterior no contiene el prefab ni el mismo contrato de conexión.

El panel de diagnóstico muestra cliente local, rol, cantidad, propietario, personaje,
NetworkObjectId y posición. Puede mostrar un estado de espera breve mientras llegan spawn,
despawn y snapshots por canales distintos; debe terminar indicando `CHECK ... OK`.

### Archivos de esta entrega

Modificados: `CoopSessionMenu.cs`, `CoopStageOnePreview.cs`,
`Editor/CoopNetworkLifecycleChecks.cs`, `Tests/CoopLobbyStateChecks.cs`,
`Tools/validate_coop_stage1.py`, esta guía y el resumen del README.

Añadidos en `Multiplayer/Runtime`: `CoopLevelAvatar.cs`, `CoopLevelSpawnCoordinator.cs`,
`CoopSpawnPlacement.cs`, `CoopAvatarSpawnRules.cs`, sus `.meta`, la carpeta Resources con
el prefab y sus `.meta`, y `Tests/CoopAvatarSpawnChecks.cs`.
No se toca el jugador ni la escena del prototipo aislado.

### Verificación disponible y límites

`python Tools/validate_coop_stage1.py` compila runtime y Editor contra las DLL instaladas.
Ejecuta las 26 reglas del lobby y 251 comprobaciones de aparición: todas las combinaciones
de personajes de 2–4 clientes, identidades desordenadas, modelos repetidos, cantidades
inválidas, objetos duplicados/ausentes, modelos o propietarios equivocados y limpieza al salir.
Estas comprobaciones del contrato no simulan transporte, física ni serialización de Unity.
La importación del prefab, ILPP, poses, suelo real y Relay requieren Unity y varios procesos.

En Play Mode existen dos menús de comprobación:

- `4Die > Multiplayer > Validar ciclo de NetworkManager (Play Mode)`: desde MenuScene,
  antes de abrir el lobby, comprueba bootstrap, registro del prefab y tres ciclos locales
  de arranque/cierre. No utiliza Sessions ni Relay.
- `4Die > Multiplayer > Validar aparición en Nivel3 (Play Mode)`: después de cargar desde
  el lobby, comprueba la fase, cantidades, propietarios, PlayerObjects, selección visual,
  espacio libre y separación. Repetirlo después de una desconexión.

### Prueba de dos jugadores con Editor y build

1. Abrir el proyecto con Unity 6000.6.9f1, esperar importación y comprobar consola.
   Inspeccionar el prefab nuevo: NetworkObject, CoopLevelAvatar, Animator desactivado,
   tres FBX originales y sus materiales; no debe tener motor, PlayerInput ni cámaras.
2. Construir desde MenuScene, con MenuLobby y Nivel3_3D habilitadas en la lista existente.
   No regenerar CoopPrototype ni cambiar los servicios o el perfil Cloud.
3. En Editor crear sala; en la build entrar con el código. Se necesitan identidades UGS
   distintas. Si ambos procesos comparten Authentication, utilizar otra computadora o un
   perfil de pruebas de Authentication ya configurado; esta entrega no cambia credenciales.
4. Elegir Alberto/Judy, marcar ambos Listo e iniciar en el host. Comparar ambos paneles:
   exactamente dos objetos, mismos NetworkObjectId, mismos propietarios/personajes/posiciones
   y `CHECK ... OK`. Debe haber un solo NetworkManager y ningún PlayerArmature individual activo.
5. Usar el menú de validación de aparición en Editor. Probar después Alberto/Alberto y las
   demás selecciones. Los avatares permanecen estáticos; no deben responder al teclado.
6. Salir desde el cliente: el host debe conservar su objeto, mostrar 1/1 y continuar en el
   nivel, sin mensaje de fallo de carga. En la build saliente no deben quedar avatares activos.
7. Salir del host, crear otra sala e iniciar otra vez. No debe haber duplicados, slots fantasma
   ni registros repetidos de prefabs. Probar salir durante la carga: ahí sí se cancela la sala.
8. Repetir con 3 y 4 procesos y entre redes distintas. Comprobar espacio, pose, materiales y
   consola en todos; no basta con que compile o con probar solo al host.
9. Volver al menú y probar Jugar/Continuar individual. Comparar personaje y contenido de
   `4die_save.json` antes/después de la sesión online. La aparición no emite eventos de daño,
   muerte o victoria ni enlaza avatares a los estados guardados individuales.

### Condiciones para la etapa 2.2

Antes de habilitar movimiento/cámaras: verificar importación y referencias sin errores,
2–4 avatares correctos con modelos repetidos, posiciones libres y replicadas, limpieza,
reinicio de sala, un NetworkManager y guardado individual intacto. La búsqueda falla de
forma controlada si el equipo cambia el spawn, el suelo, etiquetas o geometría cercana;
en ese caso se deben revisar las posiciones reales antes de continuar.
Los colliders visuales y la animación del avatar están desactivados intencionalmente.
El motor, autoridad del movimiento, cámara local y animación de locomoción son trabajo futuro.

## Referencia de la etapa 1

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

**El límite original de la etapa 1 era la transición.** Al llegar a `Nivel3_3D` aparecía una pantalla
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
   En la etapa 2.1 debe haber un avatar de red por participante, sin gameplay activo. En cada proceso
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
