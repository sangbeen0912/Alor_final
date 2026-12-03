using System;
using System.Linq;
using TftPrototype.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TftPrototype.Runtime
{
    public sealed partial class PrototypeGame : MonoBehaviour
    {
        private GameSession session;
        private readonly PlacementDrag drag = new PlacementDrag();
        private readonly ItemDrag itemDrag=new ItemDrag();
        private int dragControl;
        private string seedText = "1308", message = "";
        private float messageUntil, speed = 1;
        private bool paused, settings, showLog;
        private Vector2 logScroll;
        private Texture2D hexFill, hexOutline, disc;
        private Font font;
        private GUIStyle text, centered, small, heading, button, input, unitName;
        private static readonly Color Ink = new Color(.035f,.045f,.055f);
        private static readonly Color Gold = new Color(.83f,.70f,.43f);
        private static readonly Color Muted = new Color(.57f,.62f,.66f);
        private static readonly Color Ally = new Color(.34f,.77f,.87f);
        private static readonly Color Enemy = new Color(.91f,.37f,.39f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            string scene = SceneManager.GetActiveScene().name;
            if ((scene == "SampleScene" || scene == "AlgorithmDemo") &&
                UnityEngine.Object.FindFirstObjectByType<PrototypeGame>() == null)
                new GameObject("Algorithm Prototype").AddComponent<PrototypeGame>();
        }
        private void Awake() { Restart(); }
        private void Restart()
        {
            uint seed;
            if (!uint.TryParse(seedText,out seed)) { Notice("시드는 0 이상의 정수로 입력해 주세요."); return; }
            CancelDrag(); session = new GameSession(Rules.CreatePrototype(),seed);
            paused = false; settings = false; showLog = false; message = "";
        }
        private void Update()
        {
            if (session == null) return;
            if (drag.Active||itemDrag.Active)
            {
                var state = session.Snapshot;
                int version=drag.Active?drag.Version:itemDrag.Version;
                if (state.Phase != GamePhase.Preparation || state.Version != version) CancelDrag();
            }
            if (!paused) session.AdvanceBattle(Time.unscaledDeltaTime*speed);
        }
        private void OnApplicationFocus(bool focused) { if (!focused) CancelDrag(); }
        private void OnDisable() { CancelDrag(); }
        private void OnDestroy()
        {
            if (hexFill != null) Destroy(hexFill);
            if (hexOutline != null) Destroy(hexOutline);
            if (disc != null) Destroy(disc);
            if (font != null) Destroy(font);
        }
        private void CancelDrag()
        {
            drag.Cancel();
            itemDrag.Cancel();
            if (dragControl != 0 && GUIUtility.hotControl == dragControl) GUIUtility.hotControl = 0;
        }
        private void Notice(string value) { message = value; messageUntil = Time.unscaledTime+4; }
        private void Run(CommandResult result)
        {
            if (result == null || result.Success) return;
            switch (result.Message)
            {
                case "Not enough gold.": Notice("골드가 부족합니다."); break;
                case "Board unit limit reached.": Notice("배치 인원이 가득 찼습니다. 교환하거나 레벨을 올려 주세요."); break;
                case "Use the lower four rows.": Notice("아군 영역에 배치해 주세요."); break;
                case "Place at least one unit.": Notice("먼저 기물을 필드에 배치해 주세요."); break;
                case "Bench full and purchase does not create space.": Notice("대기석이 가득 찼습니다."); break;
                case "Maximum level reached.": Notice("최대 레벨입니다."); break;
                case "This unit already has three items.": Notice("아이템은 3개까지 장착할 수 있습니다.");break;
                case "These items cannot be combined.": Notice("재료 아이템끼리 조합할 수 있습니다.");break;
                case "This unique item is already equipped.": Notice("같은 고유 아이템은 중복 장착할 수 없습니다.");break;
                case "This unit already has that trait.": Notice("이미 해당 특성을 가진 기물입니다.");break;
                case "Item inventory is full.": Notice("아이템 보관함을 먼저 비워 주세요.");break;
                default: Notice(result.Message); break;
            }
        }
        private static Rect RectOf(FieldRect r) { return new Rect((float)r.X,(float)r.Y,(float)r.Width,(float)r.Height); }
        private static Vector2 VectorOf(FieldPoint p) { return new Vector2((float)p.X,(float)p.Y); }
        private void InitializeGraphics()
        {
            font = Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Arial"},18);
            text = new GUIStyle(GUI.skin.label) { font=font,fontSize=18,alignment=TextAnchor.MiddleLeft };
            text.normal.textColor = Color.white;
            centered = new GUIStyle(text) { alignment=TextAnchor.MiddleCenter };
            small = new GUIStyle(text) { fontSize=14 };
            heading = new GUIStyle(text) { fontSize=26,fontStyle=FontStyle.Bold };
            button = new GUIStyle(centered) { fontSize=18,fontStyle=FontStyle.Bold };
            unitName = new GUIStyle(small) { alignment=TextAnchor.MiddleCenter };
            input = new GUIStyle(GUI.skin.textField) { font=font,fontSize=18 };
            hexFill = ShapeTexture(false,false); hexOutline = ShapeTexture(true,false); disc = ShapeTexture(false,true);
        }
        private static Texture2D ShapeTexture(bool outline,bool circle)
        {
            const int size=128;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.hideFlags=HideFlags.HideAndDontSave; texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                double px=(x+.5)/size*2-1, py=(y+.5)/size*2-1;
                double distance=circle?Math.Sqrt(px*px+py*py):Math.Max(Math.Abs(px),.5*Math.Abs(px)+Math.Abs(py));
                float alpha=Mathf.Clamp01((float)((1-distance)*size/2));
                if(outline)alpha*=1-Mathf.Clamp01((float)((.965-distance)*size/2));
                pixels[y*size+x]=new Color(1,1,1,alpha);
            }
            texture.SetPixels(pixels);texture.Apply(false,true);return texture;
        }
        private static void Fill(Rect rect,Color color)
        {
            Color old=GUI.color;GUI.color=old*color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;
        }
        private static void Border(Rect rect,Color color,float thickness=1)
        {
            Fill(new Rect(rect.x,rect.y,rect.width,thickness),color);
            Fill(new Rect(rect.x,rect.yMax-thickness,rect.width,thickness),color);
            Fill(new Rect(rect.x,rect.y,thickness,rect.height),color);
            Fill(new Rect(rect.xMax-thickness,rect.y,thickness,rect.height),color);
        }
        private static void Texture(Rect rect,Texture2D texture,Color color)
        {
            Color old=GUI.color;GUI.color=old*color;GUI.DrawTexture(rect,texture,ScaleMode.StretchToFill,true);GUI.color=old;
        }
        private void Label(Rect rect,string value,GUIStyle style,Color? color=null)
        {
            Color old=GUI.color;GUI.color=old*(color??Color.white);GUI.Label(rect,value,style);GUI.color=old;
        }
        private bool Button(Rect rect,string label,bool enabled=true,bool accent=false)
        {
            bool hover=rect.Contains(Event.current.mousePosition)&&enabled;
            Fill(rect,accent?new Color(.19f,.16f,.09f):hover?new Color(.12f,.15f,.17f):Ink);
            Border(rect,enabled?accent?Gold:new Color(.24f,.29f,.32f):new Color(.11f,.13f,.15f));
            bool previous=GUI.enabled;GUI.enabled=previous&&enabled;
            Color old=GUI.color;GUI.color=enabled?accent?Gold:Color.white:Muted;
            bool pressed=GUI.Button(rect,label,button);
            GUI.color=old;GUI.enabled=previous;return pressed;
        }
        private static string NameOf(ChampionDefinition definition)
        {
            string family=definition.Id.StartsWith("guard",StringComparison.Ordinal)?"수호자":
                definition.Id.StartsWith("striker",StringComparison.Ordinal)?"타격대":
                definition.Id.StartsWith("ranger",StringComparison.Ordinal)?"사수":definition.Name;
            return family==definition.Name?family:family+" "+definition.Cost;
        }
        private static Color CostColor(int cost)
        {
            switch(cost){case 2:return new Color(.31f,.76f,.45f);case 3:return new Color(.29f,.61f,.97f);
                case 4:return new Color(.73f,.44f,.94f);case 5:return Gold;default:return new Color(.64f,.69f,.73f);}
        }
        private void DrawUnit(Vector2 point,string name,int star,Color color,float health=1,bool ghost=false,float shield=0)
        {
            Color old=GUI.color;if(ghost)GUI.color=new Color(1,1,1,.18f);
            Texture(new Rect(point.x-23,point.y-23,46,46),disc,color);
            Texture(new Rect(point.x-20,point.y-20,40,40),disc,new Color(.055f,.075f,.09f));
            string symbol=name.StartsWith("수호자",StringComparison.Ordinal)?"◆":name.StartsWith("사수",StringComparison.Ordinal)?"◎":"▲";
            Label(new Rect(point.x-22,point.y-22,44,42),symbol,centered,color);
            Label(new Rect(point.x-44,point.y-45,88,16),new string('★',star),unitName,Gold);
            if(shield>0)Fill(new Rect(point.x-29,point.y-31,58*Mathf.Clamp01(shield),2),Color.white);
            Fill(new Rect(point.x-29,point.y-27,58,4),new Color(.15f,.18f,.20f));
            Fill(new Rect(point.x-29,point.y-27,58*Mathf.Clamp01(health),4),color);
            Label(new Rect(point.x-49,point.y+22,98,20),name,unitName);GUI.color=old;
        }
        private void HandlePointer(GameState state,FieldPoint pointer)
        {
            var e=Event.current;dragControl=GUIUtility.GetControlID(FocusType.Passive);
            if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape)
            {CancelDrag();settings=false;showLog=false;e.Use();return;}
            if(drag.Active&&(state.Phase!=GamePhase.Preparation||state.Version!=drag.Version))CancelDrag();
            if(itemDrag.Active&&(state.Phase!=GamePhase.Preparation||state.Version!=itemDrag.Version))CancelDrag();
            if(e.type==EventType.MouseDown&&e.button==0&&state.Phase==GamePhase.Preparation&&!settings)
            {
                int itemSlot=FieldLayout.ItemAt(pointer);
                if(itemDrag.Begin(state,itemSlot)){GUIUtility.hotControl=dragControl;e.Use();return;}
                int tile=FieldLayout.TileAt(pointer),bench=FieldLayout.BenchAt(pointer);
                int unit=tile>=0?state.Board[tile]:bench>=0?state.Bench[bench]:0;
                if(drag.Begin(state,unit)){GUIUtility.hotControl=dragControl;e.Use();}
            }
            else if((drag.Active||itemDrag.Active)&&e.type==EventType.MouseDrag&&e.button==0)e.Use();
            else if(itemDrag.Active&&e.type==EventType.MouseUp&&e.button==0)
            {
                var result=itemDrag.Release(session,pointer);
                if(GUIUtility.hotControl==dragControl)GUIUtility.hotControl=0;Run(result);e.Use();
            }
            else if(drag.Active&&e.type==EventType.MouseUp&&e.button==0)
            {
                var result=drag.Release(session,pointer);
                if(GUIUtility.hotControl==dragControl)GUIUtility.hotControl=0;
                Run(result);e.Use();
            }
        }
        private void DrawField(GameState state,FieldPoint pointer)
        {
            bool combat=state.Phase==GamePhase.Combat;
            var fighters=combat&&session.Battle!=null?session.Battle.Snapshot:new CombatUnit[0];
            int hovered=FieldLayout.TileAt(pointer);
            for(int tile=0;tile<56;tile++)
            {
                var p=VectorOf(FieldLayout.TileCenter(tile));bool own=session.Rules.Board.IsPlayerTile(tile);
                var rect=new Rect(p.x-(float)FieldLayout.HexWidth/2,p.y-52,(float)FieldLayout.HexWidth,104);
                Color edge=own?new Color(.13f,.24f,.28f):new Color(.19f,.14f,.16f);
                Color fill=own?new Color(.023f,.038f,.046f):new Color(.033f,.024f,.028f);
                if((drag.Active||itemDrag.Active)&&tile==hovered){edge=own?Ally:Enemy;fill=own?new Color(.06f,.17f,.20f):new Color(.18f,.035f,.045f);}
                else if(drag.Active&&own)edge=new Color(.22f,.39f,.43f);
                Texture(rect,hexFill,fill);Texture(rect,hexOutline,edge);
            }
            // All tiles precede all pieces, keeping labels above neighboring tile fills.
            for(int tile=0;tile<56;tile++)
            {
                Vector2 p=VectorOf(FieldLayout.TileCenter(tile));
                if(combat)
                {
                    var fighter=fighters.FirstOrDefault(x=>x.Tile==tile&&x.Alive);if(fighter==null)continue;
                    DrawUnit(p,NameOf(session.Rules.Champions[fighter.ChampionId]),fighter.Star,
                        fighter.Team==0?Ally:Enemy,(float)(fighter.Health/fighter.MaxHealth),shield:(float)(fighter.Shield/fighter.MaxHealth));
                    DrawEquipment(p,fighter.Equipment.Select(x=>x.Definition).ToArray());
                }
                else if(state.Board[tile]!=0)
                {
                    var unit=state.Units[state.Board[tile]];
                    DrawUnit(p,NameOf(session.Rules.Champions[unit.ChampionId]),unit.Star,Ally,1,drag.UnitId==unit.Id);
                    DrawEquipment(p,unit.Equipment.Select(id=>session.Rules.Items.Definitions[state.Items[id].DefinitionId]).ToArray());
                }
            }
            Label(new Rect(630,89,340,28),"배치  "+state.Board.Count(x=>x!=0)+" / "+state.Level,centered,Muted);
        }
        private void DrawBench(GameState state,FieldPoint pointer)
        {
            Label(new Rect(417,752,320,22),"대기석",small,Muted);
            for(int i=0;i<state.Bench.Length;i++)
            {
                Rect rect=RectOf(FieldLayout.Bench(i));Fill(rect,Ink);
                Border(rect,drag.Active&&rect.Contains(VectorOf(pointer))?Ally:new Color(.17f,.20f,.22f));
                int id=state.Bench[i];if(id==0)continue;var unit=state.Units[id];
                DrawUnit(VectorOf(FieldLayout.Bench(i).Center),NameOf(session.Rules.Champions[unit.ChampionId]),unit.Star,Ally,1,drag.UnitId==id);
                DrawEquipment(VectorOf(FieldLayout.Bench(i).Center),unit.Equipment.Select(item=>session.Rules.Items.Definitions[state.Items[item].DefinitionId]).ToArray());
            }
            if(drag.Active)
            {
                Rect sell=RectOf(FieldLayout.SellArea);Fill(sell,sell.Contains(VectorOf(pointer))?new Color(.21f,.07f,.07f):new Color(.085f,.035f,.04f));Border(sell,Enemy);
                var unit=state.Units[drag.UnitId];int price=session.Rules.Champions[unit.ChampionId].Cost*unit.Copies;
                Label(sell,"놓아서 판매  +"+price+" 골드",centered,Enemy);
            }
        }
        private void DrawShop(GameState state)
        {
            bool prep=state.Phase==GamePhase.Preparation;
            Fill(new Rect(0,869,1600,131),new Color(.025f,.03f,.035f));Fill(new Rect(32,869,1536,1),new Color(.20f,.17f,.10f));
            Label(new Rect(670,870,260,26),state.Gold+" 골드",centered,Gold);
            if(Button(new Rect(44,900,216,34),"경험치 구매   4 골드",prep))Run(session.BuyExperience(state.Version));
            if(Button(new Rect(44,946,216,34),"새로고침   2 골드",prep))Run(session.Reroll(state.Version));
            for(int i=0;i<state.Shop.Length;i++)
            {
                var offer=state.Shop[i];Rect card=new Rect(300+i*196,900,184,80);Fill(card,Ink);Border(card,new Color(.18f,.22f,.25f));
                if(offer==null)continue;var definition=session.Rules.Champions[offer.ChampionId];
                Fill(new Rect(card.x,card.y,card.width,3),CostColor(definition.Cost));
                Label(new Rect(card.x+14,card.y+12,156,26),NameOf(definition),text);
                Label(new Rect(card.x+14,card.y+43,110,24),definition.Cost+" 골드",small,Gold);
                bool previous=GUI.enabled;GUI.enabled=prep;
                if(GUI.Button(card,GUIContent.none,GUIStyle.none))Run(session.Buy(offer.Id,state.Version));GUI.enabled=previous;
            }
            if(Button(new Rect(1290,900,98,80),state.ShopLocked?"잠금 해제":"상점 잠금",prep))Run(session.ToggleLock(state.Version));
            string phase=state.Phase==GamePhase.Combat?"전투 중":state.Phase==GamePhase.Won?"승리":state.Phase==GamePhase.Lost?"종료":"전투 시작";
            if(Button(new Rect(1410,900,146,80),phase,prep,true)){CancelDrag();Run(session.StartBattle(state.Version));}
        }
        private void DrawTraits(GameState state)
        {
            int row=0;
            foreach(var trait in TraitSystem.Calculate(session.Rules,state).Where(x=>x.Count>0))
            {
                string name=trait.Id=="Guard"?"수호자":trait.Id=="Striker"?"타격대":"사수";
                Rect rect=new Rect(40,242+row++*78,240,70);Fill(rect,Ink);
                Fill(new Rect(rect.x,rect.y,3,rect.height),trait.Tier>0?Gold:new Color(.21f,.26f,.29f));
                Label(new Rect(rect.x+16,rect.y+4,185,25),name+"   "+trait.Count,text,trait.Tier>0?Gold:Color.white);
                string effect=trait.Tier==0?"2 / 4 / 6명 활성화":TraitDescription(trait);
                Label(new Rect(rect.x+16,rect.y+30,218,34),effect,new GUIStyle(small){fontSize=12,wordWrap=true},Muted);
            }
        }
        private void DrawInspector(GameState state,FieldPoint pointer)
        {
            if(settings||drag.Active||itemDrag.Active||state.Phase==GamePhase.Combat)return;
            int tile=FieldLayout.TileAt(pointer),bench=FieldLayout.BenchAt(pointer);
            int id=tile>=0?state.Board[tile]:bench>=0?state.Bench[bench]:0;if(id==0)return;
            var unit=state.Units[id];var definition=session.Rules.Champions[unit.ChampionId];
            Fill(new Rect(1268,250,300,350),Ink);Border(new Rect(1268,250,300,350),new Color(.20f,.27f,.30f));
            Label(new Rect(1288,266,260,34),NameOf(definition),heading);var stats=StatResolver.Resolve(session.Rules,state,unit);
            Label(new Rect(1288,314,260,26),"체력   "+Math.Round(stats.Health),text);
            Label(new Rect(1288,346,260,26),"공격력   "+Math.Round(stats.Attack)+"    방어력   "+Math.Round(stats.Armor),text);
            Label(new Rect(1288,378,260,26),"초당 공격   "+(1/stats.AttackInterval).ToString("F2"),text);
            Label(new Rect(1288,414,260,22),"장착   "+unit.Equipment.Count+" / 3",small,Gold);
            for(int i=0;i<unit.Equipment.Count;i++)Label(new Rect(1288,446+i*26,260,24),session.Rules.Items.Definitions[state.Items[unit.Equipment[i]].DefinitionId].Name,small);
            Label(new Rect(1288,566,260,22),"판매하면 아이템이 반환됩니다.",small,Muted);
        }
        private void DrawSettings(GameState state)
        {
            if(!settings)return;
            Fill(new Rect(1220,96,348,610),new Color(.035f,.045f,.055f));Border(new Rect(1220,96,348,610),new Color(.25f,.29f,.31f));
            Label(new Rect(1244,113,290,30),"설정",heading);
            if(Button(new Rect(1244,166,136,38),paused?"계속":"일시 정지"))paused=!paused;
            if(Button(new Rect(1390,166,152,38),"속도 "+speed+"배"))speed=speed==1?2:speed==2?4:1;
            Label(new Rect(1244,226,280,24),"새 게임 시드",small,Muted);
            seedText=GUI.TextField(new Rect(1244,258,298,34),seedText,input);
            if(Button(new Rect(1244,308,298,38),"새 게임"))Restart();
            if(Button(new Rect(1244,360,298,38),showLog?"기록 닫기":"기록 보기"))showLog=!showLog;
            Label(new Rect(1244,425,296,24),"시험용 기물 · 수치 · 10라운드",small,Muted);
            Label(new Rect(1244,453,296,24),"시험용 아이템 15조합 · 스킬 미포함",small,Muted);
            if(showLog)
            {
                var log=state.Phase==GamePhase.Combat&&session.Battle!=null?session.Battle.Log:state.History;
                Fill(new Rect(300,210,890,490),new Color(.02f,.03f,.04f));Border(new Rect(300,210,890,490),Muted);
                logScroll=GUI.BeginScrollView(new Rect(316,228,858,452),logScroll,new Rect(0,0,825,Math.Max(440,log.Count*26)));
                for(int i=0;i<log.Count;i++)Label(new Rect(0,i*26,825,26),log[i],small);GUI.EndScrollView();
            }
        }
        private void OnGUI()
        {
            if(session==null)return;if(text==null)InitializeGraphics();
            // Capture screen coordinates before changing GUI.matrix.
            Vector2 raw=Event.current.mousePosition;
            FieldPoint pointer=FieldLayout.FromScreen(raw.x,raw.y,Screen.width,Screen.height);
            currentPointer=pointer;hoveredEquipment=null;
            float scale=Mathf.Min(Screen.width/1600f,Screen.height/1000f);Matrix4x4 old=GUI.matrix;
            Fill(new Rect(0,0,Screen.width,Screen.height),Color.black);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1600*scale)/2,(Screen.height-1000*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
            var state=session.Snapshot;HandlePointer(state,pointer);state=session.Snapshot;
            Label(new Rect(40,28,200,42),"TFT",heading,Gold);Label(new Rect(40,70,180,20),"프로토타입",small,Muted);
            string phase=state.Phase==GamePhase.Preparation?"준비":state.Phase==GamePhase.Combat?"전투":state.Phase==GamePhase.Won?"최종 승리":"게임 종료";
            Label(new Rect(580,24,440,34),"라운드 "+state.Round+"   ·   "+phase,new GUIStyle(heading){alignment=TextAnchor.MiddleCenter});
            Label(new Rect(580,61,440,24),"레벨 "+state.Level+"   경험치 "+state.Experience+" / "+session.Rules.ExperienceToNext[state.Level],centered,Muted);
            Label(new Rect(1260,29,165,34),"목숨   "+state.Lives,text);
            if(Button(new Rect(1452,28,104,38),"설정")){CancelDrag();settings=!settings;}
            DrawField(state,pointer);DrawBench(state,pointer);DrawShop(state);DrawTraits(state);DrawInspector(state,pointer);DrawItems(state,pointer);
            if(Time.unscaledTime<messageUntil&&message.Length>0)
            {
                Fill(new Rect(390,714,820,36),new Color(.12f,.08f,.035f));Label(new Rect(400,714,800,36),message,centered,Gold);
            }
            if(state.Phase==GamePhase.Won||state.Phase==GamePhase.Lost)
            {
                Fill(new Rect(565,362,470,110),new Color(.035f,.045f,.055f,.96f));Border(new Rect(565,362,470,110),Gold);
                Label(new Rect(585,378,430,38),state.Phase==GamePhase.Won?"승리":"게임 종료",new GUIStyle(heading){alignment=TextAnchor.MiddleCenter},Gold);
                if(Button(new Rect(680,427,240,32),"다시 시작"))Restart();
            }
            DrawSettings(state);
            if(drag.Active&&state.Units.ContainsKey(drag.UnitId))
            {
                var unit=state.Units[drag.UnitId];DrawUnit(VectorOf(pointer),NameOf(session.Rules.Champions[unit.ChampionId]),unit.Star,Ally);GUI.changed=true;
            }
            if(itemDrag.Active&&state.Items.ContainsKey(itemDrag.ItemId))
                DrawItemIcon(new Rect((float)pointer.X-21,(float)pointer.Y-21,42,42),session.Rules.Items.Definitions[state.Items[itemDrag.ItemId].DefinitionId],true);
            GUI.matrix=old;
        }
    }
}
