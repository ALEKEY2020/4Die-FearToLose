using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Netcode;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;

namespace FourDie.Multiplayer
{
    /// <summary>Self-contained prototype menu: session API handles NGO + Relay startup.</summary>
    public class CoopSessionMenu : MonoBehaviour
    {
        private ISession session;
        private string joinCode = "";
        private string status = "Preparado. Vincula Unity Services antes de conectar.";
        private bool busy;
        private readonly int maxPlayers = 4;

        private async Task InitializeAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private async Task CreateAsync()
        {
            if (busy || session != null) return;
            busy = true;
            status = "Creando sala con Relay...";
            try
            {
                await InitializeAsync();
                var options = new SessionOptions { MaxPlayers = maxPlayers }.WithRelayNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(options);
                joinCode = session.Code;
                status = "Sala creada. Comparte el código y espera a los jugadores.";
            }
            catch (Exception ex)
            {
                status = "No se pudo crear la sala: " + ex.Message;
                Debug.LogException(ex);
            }
            finally { busy = false; }
        }

        private async Task JoinAsync()
        {
            if (busy || session != null) return;
            busy = true;
            status = "Conectando...";
            try
            {
                await InitializeAsync();
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(joinCode.Trim());
                status = "Sesión aceptada. Verifica conexión NGO y personajes.";
            }
            catch (Exception ex)
            {
                status = "No se pudo entrar: " + ex.Message;
                Debug.LogException(ex);
            }
            finally { busy = false; }
        }

        private async Task LeaveAsync()
        {
            if (busy || session == null) return;
            busy = true;
            try
            {
                await session.LeaveAsync();
                session = null;
                status = "Desconectado.";
            }
            catch (Exception ex) { status = ex.Message; Debug.LogException(ex); }
            finally { busy = false; }
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12, 12, 355, 255), GUI.skin.box);
            GUILayout.Label("4Die - Prototipo cooperativo online");
            GUILayout.Label("Conexión: " + (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening ? "Activa" : "Sin conectar"));
            GUILayout.Label("Jugadores NGO: " + (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer ? NetworkManager.Singleton.ConnectedClientsIds.Count.ToString() : "--"));
            if (session == null)
            {
                GUI.enabled = !busy;
                if (GUILayout.Button("Crear sala (máximo 4)")) _ = CreateAsync();
                GUILayout.Label("Código para unirse:");
                joinCode = GUILayout.TextField(joinCode, 16);
                if (GUILayout.Button("Unirse con código")) _ = JoinAsync();
            }
            else
            {
                GUILayout.Label("Código de sala: " + session.Code);
                GUI.enabled = !busy;
                if (GUILayout.Button("Salir de la sala")) _ = LeaveAsync();
            }
            GUI.enabled = true;
            GUILayout.Label(status);
            GUILayout.EndArea();
        }
    }
}
