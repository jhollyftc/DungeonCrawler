using UnityEngine;

namespace DungeonGen
{
    /// Action results and discovery text. Controls are owned by PlayerInteractor.
    [DisallowMultipleComponent]
    public class PlayerMessage : MonoBehaviour
    {
        [Tooltip("Minimum time in seconds. Longer messages get additional reading time.")]
        public float holdTime=3.8f;
        public float fadeTime=.75f;
        public int fontSize=17;
        [Range(0,.5f)] public float heightFraction=.21f;

        static PlayerMessage instance;
        string text, next;
        float shownAt, duration;

        public static void Show(string message)
        {
            if(string.IsNullOrWhiteSpace(message))return;
            if(!instance)
            {
                instance=new GameObject("PlayerMessage").AddComponent<PlayerMessage>();
                DontDestroyOnLoad(instance.gameObject);
            }
            instance.Offer(message);
        }

        void Awake()
        {
            if(instance && instance!=this){Destroy(gameObject);return;}
            instance=this;
        }

        void Offer(string message)
        {
            if(text==message && Time.time-shownAt<duration)return;
            // Keep just the newest result in a rapid burst. A long discovery gets
            // its reading time, short pickup messages can make way for the next.
            float minimum=text!=null && text.Length>37 ? duration : Mathf.Min(duration,2.65f);
            if(text!=null && Time.time-shownAt<minimum)
            {
                next=message;
                duration=minimum;
                return;
            }
            Present(message);
        }

        void Present(string value)
        {
            text=value;
            next=null;
            shownAt=Time.time;
            duration=Mathf.Max(holdTime,FieldHUD.ReadingTime(value));
        }

        internal static void Withdraw(string message)
        {
            if(!instance)return;
            if(instance.next==message)instance.next=null;
            if(instance.text!=message)return;
            if(instance.next!=null)instance.Present(instance.next);
            else instance.text=null;
        }

        internal static void Clear()
        {
            if(instance)instance.text=instance.next=null;
        }

        void LateUpdate()
        {
            if(text==null || FieldHUD.Hidden)return;
            float age=Time.time-shownAt;
            float fade=next==null?fadeTime:.22f;
            if(age>=duration+fade)
            {
                if(next!=null)Present(next);
                else text=null;
                return;
            }
            float opacity=Mathf.SmoothStep(0,1,Mathf.Min(age/.16f,1-(age-duration)/Mathf.Max(.01f,fade)));
            FieldHUD.Caption(text,opacity,false,Mathf.Max(fontSize,FieldHUD.Size),.5f-heightFraction);
        }
    }
}
