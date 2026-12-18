# 4Die: Fear to Lose

La primera etapa online integra el menú y lobby originales con **Sessions, Relay y Netcode
for GameObjects**, para 2–4 participantes con selección de personaje y estado Listo.
El modo individual conserva su recorrido. Los avatares online de `Nivel3_3D` se mueven
y saltan con autoridad del Host y cada participante tiene su cámara local.
Los avatares pueden cruzarse entre sí y siguen colisionando con el laberinto.
La etapa 2.4 sincroniza locomoción, salto, caída y aterrizaje de Alberto, Judy y Andrés.
La etapa 2.5 añade salud por avatar, daño de cristales y zonas tóxicas, y vendajes
compartidos. La etapa 2.6 incorpora al Guardián original con IA y daño resueltos
en el Host. Editor y ejecutable deben usar el protocolo 6.
Consulta [la guía de implementación y pruebas](GUIA_MULTIJUGADOR_4DIE.md).

**4Die: Fear to Lose** es un proyecto de videojuego competitivo diseñado para 4 jugadores, donde la rivalidad directa. la tensión constante y las traiciones entre amigos son los pilares de la experiencia. 

## 🕹️ Minijuegos y Mecánicas
El juego pone a prueba los nervios, reflejos y la estrategia de los participantes a través de cuatro pruebas principales:
1. **¡Buena Suerte!**: Una ronda de azar puro basada en cartas donde el puntaje más bajo arranca con desventaja de vida.
2. **Melodía Mortal**: Una variante tensa del juego de las sillas, combinando movimiento libre y castigos por anticipación.
3. **Llave a la Libertad**: Una prueba de precisión de pulso donde se debe guiar una llave por caminos estrechos sin tocar los bordes.
4. **Condena Eléctrica**: Presión extrema por teclado bajo la amenaza de una cabina que se llena de agua.

## 🧠 Enfoque de Diseño (Marco MDA)
* **Reto (Challenge):** Minijuegos exigentes donde cada segundo cuenta.
* **Dinámica Grupal (Fellowship):** Alianzas temporales y gestión de objetos de cura.
* **Impacto Sensorial (Sensation):** Atmósfera de tensión con elementos visuales y sonoros asfixiantes.

## ♿ Accesibilidad
El proyecto incluye adaptaciones básicas de accesibilidad para garantizar que las barreras no afecten la experiencia:
* **Área Motora:** Controles flexibles (soporte para teclado, ratón y mandos).
* **Área Auditiva:** Sincronización de luces visuales y vibración para eventos de audio.
* **Área Visual:** Indicadores numéricos claros e interfaz amigable para personas con daltonismo.

---

