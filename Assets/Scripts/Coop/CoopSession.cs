using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;

namespace DungeonGen
{
    // One persistent connection. Scene objects never survive a floor change.
    [DefaultExecutionOrder(15000)]
    public sealed partial class CoopSession : MonoBehaviour
    {
        enum Msg : byte { Hello, Start, Floor, Ready, Pose, Actors, Hit, Hurt, Result, Use, Claim, Grant, Taken, Revive, Drop, Mark, Effect, Arrow, Shade, Push, Bodies, Strike, Cut, Grate, Hold, Held, Release, CancelHold, Sound, Toss, Shove, Ember, Stone, GoblinLine, GoblinTalk, GoblinTemper }
        const ushort Port=7777;
        const int Protocol=7044;
        static CoopSession current;
        public static bool Live => current && current.playing;
        public static bool Guest => Live && !current.host;
        public static bool Down => Live && current.self && current.self.Current<=0;
        public static Transform Ally => Live && current.peer && current.peer.gameObject.activeSelf ? current.peer : null;
        internal static int? Seed => Live ? current.seed : (int?)null;
        bool host, playing, attached, stopped, ready, peerReady, changing;
        int seed, generation;
        ulong other;
        float hello, deadline, nextPose, nextWorld, lastSeen;
        NetworkManager net;
        ISession session;
        Action<string> status;
        MainMenuController menu;
        bool background;
        public static void Cancel()
        {
            if(current) current.Close("");
        }
        internal static void Connect(MainMenuController menu,bool host,bool lan,string address,Action<string> report)
        {
            if(current) return;
            var go=new GameObject("Forgotten co-op");
            DontDestroyOnLoad(go);
            current=go.AddComponent<CoopSession>();
            current.menu=menu;
            current.host=host;
            current.status=report;
            current.background=Application.runInBackground;
            Application.runInBackground=true;
            SceneManager.sceneLoaded+=current.Loaded;
            PlayerMelee.ArcaneBurst+=current.Cast;
            current.Open(lan,address.Trim());
        }
        async void Open(bool lan,string address)
        {
            try
            {
                status("Connecting…");
                deadline=Time.realtimeSinceStartup+45;
                var transport=gameObject.AddComponent<UnityTransport>();
                net=gameObject.AddComponent<NetworkManager>();
                net.NetworkConfig=new NetworkConfig {NetworkTransport=transport,EnableSceneManagement=false,
                    ProtocolVersion=Protocol,TickRate=30,ConnectionApproval=lan};
                net.OnClientDisconnectCallback+=Disconnected;
                if(lan)
                {
                    if(!host && (!System.Net.IPAddress.TryParse(address,out var ip) ||
                        ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork))
                        throw new ArgumentException("Enter the host’s IPv4 address.");
                    transport.SetConnectionData(host?"127.0.0.1":address,Port,"0.0.0.0");
                    if(host)
                    {
                        net.ConnectionApprovalCallback=(req,res)=>{
                            res.Approved=!playing && net.ConnectedClientsIds.Count<2;
                            res.CreatePlayerObject=false;
                        };
                        if(!net.StartHost()) throw new Exception("Could not listen on UDP 7777.");
                        deadline=0;
                        status("Waiting for a companion on LAN · UDP 7777");
                    }
                    else if(!net.StartClient()) throw new Exception("Could not connect.");
                    return;
                }
                if(UnityServices.State!=ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(host?"keeper":"wanderer"));
                if(stopped)return;
                if(!AuthenticationService.Instance.IsSignedIn)await AuthenticationService.Instance.SignInAnonymouslyAsync();
                if(stopped)return;
                session=host ? await MultiplayerService.Instance.CreateSessionAsync(
                    new SessionOptions{MaxPlayers=2,IsPrivate=true}.WithRelayNetwork()) :
                    await MultiplayerService.Instance.JoinSessionByCodeAsync(address.ToUpperInvariant());
                if(stopped){await session.LeaveAsync();return;}
                if(host){deadline=0;status("Invite code   "+session.Code);}
            }
            catch(Exception ex)
            {
                if(stopped)return;
                Debug.LogWarning("[Coop] "+ex.Message);
                Close(lan?"Check the address and UDP port 7777.":"Online session failed. Check code or use LAN.");
            }
        }
        void Disconnected(ulong id)
        {
            if(!stopped && (!host || playing && id==other)) lost=true;
        }
        bool lost;
        internal static bool Waiting=>Live && !current.changing && (!current.ready || !current.peerReady);
        void Close(string reason)
        {
            if(stopped)return;
            stopped=true;
            SceneManager.sceneLoaded-=Loaded;
            PlayerMelee.ArcaneBurst-=Cast;
            Application.runInBackground=background;
            if(net)
            {
                net.OnClientDisconnectCallback-=Disconnected;
                if(attached && net.CustomMessagingManager!=null)net.CustomMessagingManager.OnUnnamedMessage-=Receive;
                net.Shutdown();
            }
            if(session!=null) Leave(session);
            FreeRemote();
            if(peer)Destroy(peer.gameObject);
            if(menu && reason!="")status(reason);
            if(playing && reason!="" && !menu)
            {
                Debug.Log("[Coop] "+reason);
                if(host)
                {
                    if(self && self.Current<=0)self.Recover();
                    CoopNotice.Show("Companion disconnected · Continuing solo");
                }
                else
                {
                    Time.timeScale=1;
                    SceneManager.LoadSceneAsync("MainMenu");
                }
            }
            current=null;
            Destroy(gameObject);
        }
        static async void Leave(ISession s)
        {
            try{await s.LeaveAsync();}catch(Exception ex){Debug.LogWarning(ex.Message);}
        }
        void OnApplicationQuit(){if(!stopped)Close("");}
        void OnDestroy(){if(current==this)Close("");}
        void Loaded(Scene scene,LoadSceneMode mode)
        {
            if(scene.name=="MainMenu"){Close("");return;}
            if(scene.name!="DungeonProc")return;
            ResetWorld();
            changing=false;
            lastSeen=Time.realtimeSinceStartup;
        }
        void Update()
        {
            float t=Time.realtimeSinceStartup;
            if(stopped)return;
            #if DEVELOPMENT_BUILD && !UNITY_EDITOR
            while(delayed.Count!=0 && t>=delayed.Peek().when)
            {
                var msg=delayed.Dequeue();
                Process(msg.sender,msg.bytes);
            }
#endif
            if(lost || (!playing && deadline>0 && t>deadline) || (playing && t-lastSeen>55))
            {Close("Connection lost. Please try again.");return;}
            if(!net || !net.IsListening || net.CustomMessagingManager==null)return;
            if(!attached){net.CustomMessagingManager.OnUnnamedMessage+=Receive;attached=true;}
            if(!playing)
            {
                if(!host && net.IsConnectedClient && t>=hello){hello=t+.5f;Send(Msg.Hello);}
                return;
            }
            if(changing)return;
            if(!ready)
            {
                if(!Bind())return;
                ready=true;
                Send(Msg.Ready);
            }
            if(!peerReady)return;
            if(t>=scan){scan=t+.25f;RefreshObjects();}
            if(t>=nextPose){nextPose=t+.05f;SendPose();}
            if(host && t>=nextWorld){nextWorld=t+.1f;SendWorld();}
            CheckRevive();
        }
        void Send(Msg op,Action<BinaryWriter> fill=null,bool fast=false)
        {
            if(stopped || !attached || !net.IsListening)return;
            using var stream=new MemoryStream(256);
            using var b=new BinaryWriter(stream);
            b.Write((byte)op);b.Write(generation);
            fill?.Invoke(b);
            int n=(int)stream.Length;
            using var writer=new FastBufferWriter(n,Allocator.Temp);
            writer.WriteBytesSafe(stream.GetBuffer(),n);
            net.CustomMessagingManager.SendUnnamedMessage(other,writer,fast?NetworkDelivery.Unreliable:NetworkDelivery.ReliableFragmentedSequenced);
        }
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        readonly System.Collections.Generic.Queue<(float when,ulong sender,byte[] bytes)> delayed=new();
        readonly bool simulate=Array.IndexOf(Environment.GetCommandLineArgs(),"-coopDelay")>=0;
        int packet;
#endif
        void Receive(ulong sender,FastBufferReader data)
        {
            if(stopped || data.Length<5 || data.Length>32768 || sender==net.LocalClientId || (playing && sender!=other))return;
            byte[] bytes=new byte[data.Length];
            data.ReadBytesSafe(ref bytes,bytes.Length);
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            if(simulate)
            {
                if((bytes[0]==(byte)Msg.Pose || bytes[0]==(byte)Msg.Actors) && ++packet%13==0)return;
                delayed.Enqueue((Time.realtimeSinceStartup+.085f,sender,bytes));
                return;
            }
#endif
            Process(sender,bytes);
        }
        void Process(ulong sender,byte[] bytes)
        {
            using var b=new BinaryReader(new MemoryStream(bytes));
            try
            {
                var op=(Msg)b.ReadByte();
                if(b.ReadInt32()!=generation)return;
                lastSeen=Time.realtimeSinceStartup;
                if(!playing)
                {
                    if(host && op==Msg.Hello)
                    {
                        other=sender;
                        seed=UnityEngine.Random.Range(1,int.MaxValue);
                        Send(Msg.Start,w=>w.Write(seed));
                    }
                    else if(!host && op==Msg.Start)seed=b.ReadInt32();
                    else return;
                    playing=changing=true;
                    Debug.Log("[Coop] starting seed "+seed);
                    menu.OnPlayPressed();
                    return;
                }
                if(op==Msg.Ready){peerReady=true;return;}
                if(op==Msg.Floor && !host)
                {
                    int from=b.ReadInt32(),to=b.ReadInt32(),next=b.ReadInt32();
                    Advance(next);
                    FloorTransition.Begin(from,to,next);
                    return;
                }
                if(ready && !changing)ReadWorld(op,b);
            }
            catch(IOException){lost=true;}
        }
        void Advance(int next)
        {
            seed=next;generation++;changing=true;ready=peerReady=false;
        }
        internal static bool Travel(int from,int to,ref int? next)
        {
            if(!Live || current.changing)return true;
            if(!current.host || !current.peerReady){CoopNotice.Show("The host leads the descent");return false;}
            int value=next??UnityEngine.Random.Range(1,int.MaxValue);
            next=value;
            current.Send(Msg.Floor,w=>{w.Write(from);w.Write(to);w.Write(value);});
            current.Advance(value);
            return true;
        }
    }
    sealed class CoopNotice:MonoBehaviour
    {
        string message;
        internal static void Show(string s)
        {
            var go=new GameObject("Co-op notice");
            go.AddComponent<CoopNotice>().message=s;
            Destroy(go,4);
        }
        void OnGUI(){GUI.Box(new Rect(Screen.width/2-180,60,360,32),message);}
    }
}
