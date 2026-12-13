#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Game.Core.Modes;
using Unity.Collections;
using Unity.Netcode;

namespace Game.Infrastructure.Multiplayer
{
    internal sealed class EditorDuelSession : IPvpSessionService
    {
        private const string Channel = "game.local-duel";
        private const byte BootReadyMessage = byte.MaxValue;
        private static readonly byte[] EmptyPayload = Array.Empty<byte>();
        private readonly NetworkManager _manager;
        private readonly ulong _peerClientId;
        private readonly string _peerPlayerId;
        private readonly Queue<PvpMessage> _inbox = new();
        private bool _localReady;
        private bool _peerReady;

        public EditorDuelSession(NetworkManager manager, ulong peerClientId, PvpSessionRole role, string peerPlayerId)
        {
            _manager = manager;
            _peerClientId = peerClientId;
            _peerPlayerId = peerPlayerId;
            Role = role;
            _manager.CustomMessagingManager.RegisterNamedMessageHandler(Channel, Receive);
            _manager.OnClientDisconnectCallback += OnDisconnected;
        }

        public bool IsConnected => _localReady && _peerReady;
        public bool IsPeerBootReady { get; private set; }
        public PvpSessionRole Role { get; }
        public string LocalPlayerId { get; private set; } = string.Empty;

        public event Action<PvpMessage> MessageReceived;
        public event Action<string> PlayerDisconnected;

        public void SignalBootReady()
        {
            Write(BootReadyMessage, EmptyPayload);
        }

        public void Connect(string matchId, string localPlayerId, PvpSessionRole role, Action<bool> onConnected)
        {
            LocalPlayerId = localPlayerId;
            _localReady = true;
            Write((byte)PvpMessageKind.None, EmptyPayload);
            onConnected?.Invoke(true);
        }

        public void Send(PvpMessageKind kind, byte[] payload)
        {
            if (IsConnected)
            {
                Write((byte)kind, payload);
            }
        }

        private void Write(byte kind, byte[] payload)
        {
            using var writer = new FastBufferWriter(payload.Length + 1, Allocator.Temp);
            writer.WriteByteSafe(kind);
            if (payload.Length > 0)
            {
                writer.WriteBytesSafe(payload, payload.Length);
            }

            _manager.CustomMessagingManager.SendNamedMessage(
                Channel, _peerClientId, writer, NetworkDelivery.ReliableFragmentedSequenced);
        }

        private void Receive(ulong clientId, FastBufferReader reader)
        {
            if (clientId != _peerClientId || !reader.TryBeginRead(1))
            {
                return;
            }

            reader.ReadByte(out var kind);
            if (kind == BootReadyMessage)
            {
                if (!IsPeerBootReady)
                {
                    IsPeerBootReady = true;
                    SignalBootReady();
                }

                return;
            }

            if (kind == (byte)PvpMessageKind.None)
            {
                var firstReadyMessage = !_peerReady;
                _peerReady = true;
                if (firstReadyMessage && _localReady)
                {
                    Write((byte)PvpMessageKind.None, EmptyPayload);
                }

                return;
            }

            var remaining = reader.Length - reader.Position;
            var payload = new byte[remaining];
            if (remaining > 0)
            {
                reader.ReadBytesSafe(ref payload, remaining);
            }

            _inbox.Enqueue(new PvpMessage(_peerPlayerId, (PvpMessageKind)kind, payload));
        }

        public void Tick(float deltaSeconds)
        {
            while (IsConnected && _inbox.Count > 0)
            {
                MessageReceived?.Invoke(_inbox.Dequeue());
            }
        }

        private void OnDisconnected(ulong clientId)
        {
            if (clientId != _peerClientId && clientId != _manager.LocalClientId)
            {
                return;
            }

            _peerReady = false;
            IsPeerBootReady = false;
            _inbox.Clear();
            PlayerDisconnected?.Invoke(_peerPlayerId);
        }

        public void Disconnect()
        {
            _localReady = false;
            _peerReady = false;
            IsPeerBootReady = false;
            _inbox.Clear();
            if (_manager != null)
            {
                _manager.OnClientDisconnectCallback -= OnDisconnected;
                _manager.CustomMessagingManager?.UnregisterNamedMessageHandler(Channel);
                if (_manager.IsListening)
                {
                    _manager.Shutdown();
                }
            }
        }
    }
}
#endif
