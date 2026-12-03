using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Video de introducción a pantalla completa, antes del lobby.
/// Se omite con el botón OMITIR o con Esc, Espacio o Enter. Si el video falta o no se puede
/// reproducir en el equipo, continúa directamente: nunca deja al jugador en una pantalla negra.
/// El video está en Resources/IntroTrailer (WebM VP8, que funciona igual en Windows y Linux).
/// </summary>
public class VideoIntro : MonoBehaviour
{
    private const string RutaVideo = "IntroTrailer";
    private const float EsperaMaxima = 8f; // Segundos para empezar a verse antes de darlo por fallido

    private static VideoIntro activo;

    private VideoPlayer reproductor;
    private AudioSource audioVideo;
    private RenderTexture textura;
    private RawImage imagen;
    private Action alTerminar;
    private bool terminado;

    public static void Reproducir(Action alTerminar)
    {
        if (activo != null) return; // Doble clic en Jugar

        VideoClip clip = Resources.Load<VideoClip>(RutaVideo);
        if (clip == null)
        {
            Debug.LogWarning($"[4Die] No se encontró el video Resources/{RutaVideo}; se continúa sin introducción.");
            alTerminar?.Invoke();
            return;
        }

        activo = new GameObject("[VideoIntro]").AddComponent<VideoIntro>();
        activo.alTerminar = alTerminar;
        activo.Construir(clip);
    }

    private void Construir(VideoClip clip)
    {
        // Debajo de InterfazGlobal (500), para que el fundido a negro tape también el video
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        CanvasScaler escalador = gameObject.AddComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        UIFabrica.AsegurarEventSystem();

        UIFabrica.CrearImagen("Fondo", transform, Color.black, completa: true); // También bloquea los botones del menú

        textura = new RenderTexture((int)clip.width, (int)clip.height, 0);
        imagen = UIFabrica.CrearPantallaCompleta("Video", transform).gameObject.AddComponent<RawImage>();
        imagen.texture = textura;
        imagen.raycastTarget = false;
        imagen.enabled = false; // Hasta que haya un cuadro que mostrar
        AspectRatioFitter proporcion = imagen.gameObject.AddComponent<AspectRatioFitter>();
        proporcion.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        proporcion.aspectRatio = (float)clip.width / clip.height;

        Button omitir = UIFabrica.CrearBoton("BtnOmitir", transform, "OMITIR", Terminar);
        RectTransform rt = (RectTransform)omitir.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f); // Arriba: abajo están los subtítulos
        rt.sizeDelta = new Vector2(240f, 60f);
        rt.anchoredPosition = new Vector2(-40f, -40f);

        SilenciarMenu();
        audioVideo = gameObject.AddComponent<AudioSource>();
        audioVideo.playOnAwake = false;
        audioVideo.spatialBlend = 0f;

        reproductor = gameObject.AddComponent<VideoPlayer>();
        reproductor.playOnAwake = false;
        reproductor.isLooping = false;
        reproductor.source = VideoSource.VideoClip;
        reproductor.renderMode = VideoRenderMode.RenderTexture;
        reproductor.targetTexture = textura;
        reproductor.audioOutputMode = VideoAudioOutputMode.AudioSource;
        reproductor.clip = clip;
        reproductor.EnableAudioTrack(0, true);
        reproductor.SetTargetAudioSource(0, audioVideo);
        reproductor.loopPointReached += _ => Terminar();
        reproductor.errorReceived += (_, mensaje) =>
        {
            Debug.LogWarning("[4Die] No se pudo reproducir la introducción: " + mensaje);
            Terminar();
        };
        StartCoroutine(Empezar());
    }

    private IEnumerator Empezar()
    {
        // Sin botón seleccionado: si no, Enter o Espacio volverían a pulsar Jugar
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        reproductor.Prepare();
        float limite = Time.realtimeSinceStartup + EsperaMaxima;
        while (!reproductor.isPrepared && Time.realtimeSinceStartup < limite) yield return null;
        if (reproductor.isPrepared) reproductor.Play();
        while (reproductor.frame < 1 && Time.realtimeSinceStartup < limite) yield return null;

        if (reproductor.frame < 1)
        {
            Debug.LogWarning("[4Die] La introducción no empezó a tiempo; se continúa.");
            Terminar();
            yield break;
        }
        imagen.enabled = true;
    }

    private void Update()
    {
        Keyboard teclado = Keyboard.current;
        if (terminado || teclado == null) return;
        if (teclado.escapeKey.wasPressedThisFrame || teclado.spaceKey.wasPressedThisFrame ||
            teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame) Terminar();
    }

    private void Terminar()
    {
        if (terminado) return;
        terminado = true;
        StopAllCoroutines();
        reproductor.Pause(); // Se queda el último cuadro mientras funde a negro; se destruye al cambiar de escena
        audioVideo.Stop();
        alTerminar?.Invoke();
    }

    private void SilenciarMenu()
    {
        foreach (AudioSource fuente in FindObjectsByType<AudioSource>())
            if (fuente.isPlaying) fuente.Pause();
    }

    private void OnDestroy()
    {
        if (activo == this) activo = null;
        if (reproductor != null) reproductor.targetTexture = null;
        if (textura != null) textura.Release();
    }
}
