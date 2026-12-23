using UnityEngine;
using UnityEngine.UI;
namespace DungeonGen
{
    internal sealed partial class MenuOptions
    {
        RectTransform lobby;
        void SetupCoop(MainMenuController menu)
        {
            var links=home.Find("Menu actions");
            lobby=Panel(home.parent,"Two wanderers",540);
            var title=Label(lobby,"",0,191,560,40,ivory);
            Rule(lobby,136);
            var info=Label(lobby,"",0,-60,574,24,jade);
            var field=Rect(lobby,"Invite code",0,14,405,60);
            var bg=Tint(field,new Color32(36,48,48,255));
            bg.raycastTarget=true;
            var input=field.gameObject.AddComponent<InputField>();
            input.targetGraphic=bg;
            input.textComponent=Label(field,"",0,0,380,30,ivory);
            input.characterLimit=32;
            bool hosting=true,lan=false;
            var mode=Action(lobby,"",0,86,520,null);
            void Refresh()
            {
                mode.GetComponent<Text>().text=lan?"‹   LOCAL NETWORK   ›":"‹   ONLINE   ›";
                input.text="";
                info.text=hosting?"Waiting for you to host":lan?"Enter the host’s IPv4 address":"Enter your companion’s invite code";
                field.gameObject.SetActive(!hosting);
            }
            mode.onClick.AddListener(()=>{lan=!lan;Refresh();});
            var begin=Action(lobby,"",0,-133,420,null);
            void Enable(bool active){begin.interactable=mode.interactable=input.interactable=active;}
            begin.onClick.AddListener(()=>{
                if(!hosting && string.IsNullOrWhiteSpace(input.text))return;
                Enable(false);
                CoopSession.Connect(menu,hosting,lan,input.text,s=>{
                    if(!info)return;
                    info.text=s;
                    if(s.Contains("failed")||s.StartsWith("Check")||s.Contains("lost"))Enable(true);
                });
            });
            void Open(bool host)
            {
                hosting=host;
                title.text=host?"H O S T   C O - O P":"J O I N   C O - O P";
                begin.GetComponent<Text>().text=host?"CREATE SESSION":"JOIN SESSION";
                home.gameObject.SetActive(false);
                lobby.gameObject.SetActive(true);
                Enable(true);
                Refresh();
                mode.Select();
            }
            Action(lobby,"B A C K",0,-207,220,Back);
            Action(links,"H O S T",-95,-74,200,()=>Open(true));
            Action(links,"J O I N",123,-74,150,()=>Open(false));
            Diamond(links,28,-74,10,jade);
        }
    }
}
