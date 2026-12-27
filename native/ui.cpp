#include "ui.h"
#include <algorithm>
#include <deque>
#include <cmath>
#include <cstdio>
namespace I=ImGui;
using namespace std;
namespace {
constexpr ImU32 white=IM_COL32(250,250,250,255),muted=IM_COL32(181,181,181,255);
constexpr ImU32 edge=IM_COL32(52,52,52,255),raised=IM_COL32(38,38,38,255);
ImU32 accent,bg,card;
float k;
ImVec2 origin;
ImDrawList* dl;
ImFont *regular,*bold;
float rowY;
ImVec2 at(float x,float y){return {origin.x+x*k,origin.y+y*k};}
ImVec2 sizeOf(float w,float h){return {w*k,h*k};}
ImU32 hex(const string& s){
    unsigned c=strtoul(s.c_str(),nullptr,16);
    return IM_COL32(c>>16,(c>>8)&255,c&255,255);
}
string val(const Json& o,const char* key){return o.at(key).get<string>();}
bool on(const Json& o,const char* key){return o.at(key).get<bool>();}
float num(const Json& o,const char* key){return o.at(key).get<float>();}
void box(float x,float y,float w,float h,ImU32 fill,float radius=12,ImU32 border=0){
    dl->AddRectFilled(at(x,y),at(x+w,y+h),fill,k*radius);
    if(border)dl->AddRect(at(x,y),at(x+w,y+h),border,k*radius);
}
float width(const string& t,float sz,bool heavy=false){
    return (heavy?bold:regular)->CalcTextSizeA(sz,FLT_MAX,0,t.c_str()).x;
}
void text(float x,float y,const string& t,float sz=24,ImU32 color=white,bool heavy=false,float maxw=1200){
    dl->PushClipRect(at(x-1,y-sz),at(x+maxw,y+sz),true);
    dl->AddText(heavy?bold:regular,sz*k,at(x,y-sz*.5f),color,t.c_str());
    dl->PopClipRect();
}
void line(float x,float y,float x2,float y2,ImU32 color,float w=2){
    dl->AddLine(at(x,y),at(x2,y2),color,k*w);
}
void icon(int id,float x,float y,ImU32 c){
    auto l=[=](float a,float b,float d,float e){line(x+a,y+b,x+d,y+e,c);};
    auto circle=[=](float a,float b,float r){dl->AddCircle(at(x+a,y+b),r*k,c,32,1.9f*k);};
    switch(id){
    case 0:case 1:
        dl->AddRect(at(x-12,y-10),at(x+12,y+9),c,3*k,0,2*k);
        if(id==0){l(0,9,0,13);l(-5,13,5,13);}
        else{l(-10,6,-5,0);l(-5,0,0,5);l(-2,3,5,-4);l(5,-4,11,2);circle(-6,-5,1);}
        break;
    case 2:circle(0,-6,6);dl->PathArcTo(at(x,y+12),10*k,3.14f,6.28f);dl->PathStroke(c,0,2*k);break;
    case 3:circle(0,0,12);circle(-5,-3,1);circle(2,-6,1);circle(6,0,1);circle(1,6,3);break;
    case 4:for(int a:{-10,2})for(int b:{-10,2})dl->AddRect(at(x+a,y+b),at(x+a+8,y+b+8),c,2*k,0,2*k);break;
    case 5:circle(0,0,10);for(int a:{-1,1}){l(0,a*6,0,a*14);l(a*6,0,a*14,0);}break;
    case 6:circle(-3,-3,7);l(2,2,11,11);break;
    case 12:
        circle(0,0,11);l(-10,-5,-11,-13);l(-10,-5,-3,-7);
        dl->AddTriangleFilled(at(x-3,y-5),at(x-3,y+5),at(x+5,y),c);break;
    case 11:
        dl->AddRect(at(x-14,y-10),at(x+14,y+10),c,3*k,0,2*k);
        for(int r:{-5,0})for(int a:{-9,-3,3,9})l(a-1,r,a+1,r);
        l(-7,5,7,5);break;
    case 10:circle(0,0,12);l(0,-7,0,0);l(0,0,6,3);break;
    case 8:l(-6,7,-6,-8);l(-6,-8,10,-11);l(10,-11,10,4);
        dl->AddCircleFilled(at(x-10,y+8),5*k,c);dl->AddCircleFilled(at(x+6,y+5),5*k,c);break;
    case 9:for(int i=-1;i<=1;i++){l(-12,i*9,12,i*9);dl->AddCircleFilled(at(x+(i?5:-5),y+i*9),4*k,c);}break;
    case 7:for(int i=0;i<4;i++)box(x-12+i*7,y+6-i*5,4,5+i*5,c,0);break;
    }
}
bool hit(const char* id,float x,float y,float w,float h){
    I::SetCursorScreenPos(at(x,y));return I::InvisibleButton(id,sizeOf(w,h));
}
bool button(const string& title,float x,float y,float w=136,float h=46,bool selected=false){
    bool pressed=hit(title.c_str(),x,y,w,h);
    bool hover=I::IsItemHovered();
    box(x,y,w,h,hover?edge:raised,11,selected?accent:IM_COL32(62,62,62,255));
    float size=min(23.f,23.f*(w-12)/max(1.f,width(title,23)));
    text(x+(w-width(title,size))*.5f,y+h*.5f,title,size,selected?accent:white);
    return pressed;
}
void row(const string& label,const string& hint="",float room=475){
    box(0,rowY,790,70,card,11,edge);
    text(22,rowY+(hint.empty()?35:23),label,25,white,true,room);
    if(!hint.empty())text(22,rowY+49,hint,20,muted,false,room);
    rowY+=78;
}
bool input(const char* id,string& value,int limit,float x,float y,float w=302,ImGuiInputTextFlags flags=0){
    I::SetCursorScreenPos(at(x,y));
    I::SetNextItemWidth(w*k);
    vector<char> buf(max((int)value.size()+1,limit*4+1),0);
    copy(value.begin(),value.end(),buf.begin());
    if(!I::InputText((string("##")+id).c_str(),buf.data(),buf.size(),flags))return false;
    string next(buf.data());int n=0;
    for(size_t i=0;i<next.size();i++)if((next[i]&0xc0)!=0x80&&++n>limit){next.resize(i);break;}
    value=next;return true;
}
void grid(float x,float y,float w,float h){
    box(x,y,w,h,bg,16,edge);
    for(float a=x+13;a<x+w-5;a+=24)for(float b=y+13;b<y+h-5;b+=24)
        dl->AddCircleFilled(at(a,b),max(1.f,k),edge,4);
}
void drag(const char* id,ImVec2 pos,ImVec2 dim,const char* x,const char* y,Interface& u){
    I::SetCursorScreenPos(pos);I::InvisibleButton(id,dim);
    if(I::IsItemActive()&&I::IsMouseDragging(0,0)){
        auto delta=I::GetIO().MouseDelta,screen=I::GetIO().DisplaySize;
        u.settings[x]=clamp(pos.x+delta.x,0.f,max(0.f,screen.x-dim.x));
        u.settings[y]=clamp(pos.y+delta.y,0.f,max(0.f,screen.y-dim.y));u.dirty=true;
    }
}
}
void Interface::receive(const wchar_t* data){
    state=Json::parse(wstring(data));settings=state.at("settings");
    if(!val(state,"notice").empty())notify(val(state,"notice"));
    if(!val(state,"replayNotice").empty()){
        replayToast=val(state,"replayNotice");replayUntil=I::GetTime()+3;
        notify(replayToast);
    }
}
void Interface::notify(string msg){toast=msg;until=I::GetTime()+3;}
void Interface::toggle(const char* label,const char* key,const char* hint,const char* command){
    bool checked=on(command?state:settings,key);
    float y=rowY;row(label,hint,660);
    bool click=hit(key,690,y,95,70);
    box(708,y+19,61,32,checked?accent:IM_COL32(66,66,66,255),16);
    dl->AddCircleFilled(at(724+(checked?29:0),y+35),13*k,white,32);
    if(click){
        if(command)action=command;
        else{settings[key]=!checked;dirty=true;}
        if(on(settings,"alerts"))notify(string(label)+(checked?" · выкл.":" · вкл."));
    }
}
void Interface::color(const char* label,const char* key){
    float y=rowY;row(label);
    ImVec4 c=I::ColorConvertU32ToFloat4(hex(val(settings,key)));
    I::SetCursorScreenPos(at(470,y+13));I::SetNextItemWidth(295*k);
    if(I::ColorEdit3(key,&c.x,ImGuiColorEditFlags_DisplayHex|ImGuiColorEditFlags_NoLabel)){
        char code[10];snprintf(code,sizeof(code),"%02X%02X%02X",(int)round(c.x*255),(int)round(c.y*255),(int)round(c.z*255));
        settings[key]=code;dirty=true;
    }
}
void Interface::aim(ImVec2 c,float scale){
    float gap=num(settings,"gap")*scale,r=gap+num(settings,"length")*scale,w=num(settings,"stroke")*scale;
    auto col=hex(val(settings,"aimColor"));
    int shape=settings["shape"].get<int>();
    if(shape==0)for(int sign:{-1,1}){
        dl->AddLine({c.x+sign*gap,c.y},{c.x+sign*r,c.y},col,w);
        dl->AddLine({c.x,c.y+sign*gap},{c.x,c.y+sign*r},col,w);
    }
    if(shape==1)dl->AddCircle(c,r,col,64,w);
    if(shape==2||on(settings,"dot"))dl->AddCircleFilled(c,shape==2?(r-gap)*.5f:w*.75f,col,32);
}
void Interface::widgets(bool preview){
    const bool compactMode=on(settings,"compact");
    const auto screen=I::GetIO().DisplaySize;
    struct Part{int type;string value;float w;};
    vector<Part> parts;
    float sz=compactMode?16:25,pad=compactMode?8:20,sep=compactMode?15:51,h=compactMode?34:62;
    auto add=[&](int id,string t){
        if(compactMode&&id>=0)id=-1;
        float w=width(t,sz)+(id>=0?40.f:0.f);
        parts.push_back({id,t,w});
    };
    if(on(settings,"player")){
        parts.push_back({-2,"",compactMode?25.f:42.f});
        string nick=val(state,"nick");add(2,nick.empty()?"—":nick);
    }
    if(on(settings,"fps")){
        int fps=state["fps"].get<int>();
        add(1,fps>0?to_string(fps)+(on(settings,"unit")?" FPS":""):
            !on(state,"enabled")?"HUD выключен":!val(state,"error").empty()?"FPS · RightShift":
            on(state,"measuring")?"Замер FPS…":"Нет кадров DXGI");
    }
    if(on(settings,"ping")){
        int ms=state["latency"].get<int>();add(7,"Ping "+(ms<0?string("—"):to_string(ms))+" ms");
    }
    if(on(settings,"stopwatch")&&on(settings,"watchHud"))add(10,val(state,"watch"));
    if(on(settings,"session"))add(-1,val(state,"session"));
    if(on(settings,"graph"))parts.push_back({-3,"",120});
    for(auto& n:state["labels"])add(-4,n.get<string>());
    if(parts.empty())return;
    float w=pad*2+sep*(parts.size()-1);
    for(auto& p:parts)w+=p.w;
    auto save=origin;float old=k;
    float opacity=num(settings,"opacity");
    k=preview?k*min(num(settings,"scale"),760/w):min({num(settings,"scale"),screen.x/w,screen.y/h});
    ImVec2 dim=sizeOf(w,h);
    if(preview)origin={save.x+757*old-dim.x/2,save.y+175*old-dim.y/2};
    else origin={clamp(num(settings,"x"),0.f,max(0.f,screen.x-dim.x)),clamp(num(settings,"y"),0.f,max(0.f,screen.y-dim.y))};
    int start=dl->VtxBuffer.Size;
    box(0,0,w,h,bg,compactMode?6:16,edit?accent:IM_COL32(68,68,68,255));
    float x=pad;
    for(auto& p:parts){
        if(x>pad){
            line(x+sep/2,h*.2f,x+sep/2,h*.8f,IM_COL32(80,80,80,255),1);
            x+=sep;
        }
        if(p.type==-2)dl->AddImage(logo,at(x,h/2-p.w*.293f),at(x+p.w,h/2+p.w*.293f));
        else if(p.type==-3){
            auto& history=state.at("history");
            float peak=60;for(auto& n:history)peak=max(peak,n.get<float>());
            float prev=0;int i=0;
            for(auto& n:history){
                float y=h*(.84f-.68f*n.get<float>()/peak);
                if(i)line(x+(i-1)*1.5f,prev,x+i*1.5f,y,accent,1.6f);
                prev=y;i++;
            }
            if(i<2)text(x,h/2,"Ожидание",16,muted);
        }else{
            if(p.type>=0)icon(p.type,x+13,h/2,white);
            text(x+(p.type>=0?40:0),h/2,p.value,sz,p.type==-4?accent:white);
        }
        x+=p.w;
    }
    for(int i=start;i<dl->VtxBuffer.Size;i++){
        auto& c=dl->VtxBuffer[i].col;c=(c&0xffffff)|((unsigned)((c>>24)*opacity)<<24);
    }
    if(edit&&!preview)drag("watermark",origin,dim,"x","y",*this);
    origin=save;k=old;
}
void Interface::keys(){
    static const int codes[]={'W','A','S','D',VK_SPACE,VK_LBUTTON,VK_RBUTTON};
    static const char* labels[]={"W","A","S","D","SPACE","LMB","RMB"};
    static const float pos[][4]={{58,0,50,50},{0,58,50,50},{58,58,50,50},{116,58,50,50},{0,116,166,28},{0,152,79,44},{87,152,79,44}};
    static deque<double> clicks[2];
    static bool held[2]{};
    auto screen=I::GetIO().DisplaySize;
    k=min({num(settings,"keyScale"),screen.x/166,screen.y/196});
    auto dim=sizeOf(166,196);
    origin={clamp(num(settings,"keyX"),0.f,max(0.f,screen.x-dim.x)),clamp(num(settings,"keyY"),0.f,max(0.f,screen.y-dim.y))};
    for(int i=0;i<7;i++){
        bool down=!edit&&(GetAsyncKeyState(codes[i])&0x8000);
        auto p=pos[i];auto c=down?bg:white;
        box(p[0],p[1],p[2],p[3],((down?accent:bg)&0xffffff)|((unsigned)(255*num(settings,"opacity"))<<24),8,edit||down?accent:edge);
        float sz=i<4?24:16;
        text(p[0]+(p[2]-width(labels[i],sz,true))/2,p[1]+(i<5?p[3]/2:13),labels[i],sz,c,true);
        if(i>=5){
            auto& q=clicks[i-5];double now=I::GetTime();
            if(down&&!held[i-5])q.push_back(now);
            held[i-5]=down;
            while(!q.empty()&&q.front()<=now-1)q.pop_front();
            auto count=to_string(q.size())+" CPS";
            text(p[0]+(p[2]-width(count,14))/2,p[1]+32,count,14,down?bg:muted);
        }
    }
    if(edit)drag("keystrokes",origin,dim,"keyX","keyY",*this);
}
void Interface::draw(bool menu){
    ::regular=this->regular;::bold=this->bold;
    dirty=false;action.clear();
    auto screen=I::GetIO().DisplaySize;
    I::SetNextWindowPos({0,0});I::SetNextWindowSize(screen);
    I::Begin("Prism",nullptr,ImGuiWindowFlags_NoDecoration|ImGuiWindowFlags_NoBackground|ImGuiWindowFlags_NoSavedSettings|
        ImGuiWindowFlags_NoMove|ImGuiWindowFlags_NoBringToFrontOnFocus|ImGuiWindowFlags_NoScrollWithMouse|(menu?0:ImGuiWindowFlags_NoInputs));
    dl=I::GetWindowDrawList();
    accent=hex(val(settings,"tint"));bg=hex(val(settings,"baseColor"));
    auto c=I::ColorConvertU32ToFloat4(bg);card=I::ColorConvertFloat4ToU32({c.x*.88f+.04f,c.y*.88f+.04f,c.z*.88f+.04f,1});
    if(!menu)edit=false;
    if(menu&&!wasMenu&&!val(state,"error").empty()){page=Hud;expanded.insert("fps");stars=false;search[0]=0;}
    wasMenu=menu;
    if(menu&&I::IsKeyPressed(ImGuiKey_Escape,false)){if(edit)edit=false;else action="hide";}
    if(!menu&&on(settings,"vignette")){
        const float strength=num(settings,"shade");
        // Interpolate opacity across a small mesh rather than capturing the game.
        constexpr int cols=32,rows=20;
        auto shade=[strength](int x,int y){
            float u=2.f*x/cols-1,v=2.f*y/rows-1;
            float t=clamp((u*u+v*v-.18f)/1.82f,0.f,1.f);
            return IM_COL32(0,0,0,int(255*strength*t*t*(3-2*t)));
        };
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
            dl->AddRectFilledMultiColor({screen.x*x/cols,screen.y*y/rows},
                {screen.x*(x+1)/cols,screen.y*(y+1)/rows},
                shade(x,y),shade(x+1,y),shade(x+1,y+1),shade(x,y+1));
        }
    }
    if(!menu&&on(settings,"bars")){
        float height=round(screen.y*num(settings,"barHeight"));
        dl->AddRectFilled({0,0},{screen.x,height},IM_COL32_BLACK);
        dl->AddRectFilled({0,screen.y-height},screen,IM_COL32_BLACK);
    }
    if(menu&&!edit)panel();
    else if(edit||on(state,"enabled")){
        if(on(settings,"cross")&&!edit)aim({screen.x/2,screen.y/2},1);
        k=1;origin={};widgets(false);
        if(on(settings,"keys"))keys();
        if(edit){
            k=1;origin={};if(button("Готово",screen.x/2-82,screen.y-76,164,50,true))edit=false;
        }
    }
    if(!menu&&I::GetTime()<replayUntil){
        k=1;origin={};
        float w=min(screen.x-12,width(replayToast,20)+36);
        box((screen.x-w)/2,20,w,44,bg,10,accent);
        text((screen.x-w)/2+18,42,replayToast,20,white,false,w-30);
    }
    I::End();
}

namespace {
void pill(float x,float y,bool on){
    box(x,y,56,30,on?accent:IM_COL32(66,69,75,255),15);
    dl->AddCircleFilled(at(x+(on?41:15),y+15),11*k,on?IM_COL32(18,28,34,255):white,24);
}
wstring lower(const string& t){
    wstring w(t.size(),0);
    w.resize(MultiByteToWideChar(CP_UTF8,0,t.data(),(int)t.size(),w.data(),(int)t.size()));
    CharLowerBuffW(w.data(),(DWORD)w.size());return w;
}
void chevron(float x,float y,bool open){
    float d=open?-4:4;
    line(x-7,y-d,x,y+d,muted,2.5f);line(x,y+d,x+7,y-d,muted,2.5f);
}
}
void Interface::cards(){
    float bottom[2]={};
    int count=0;
    auto base=origin;
    auto query=lower(search);
    auto& fav=settings["favorites"];
    auto& mods=settings["modules"];
    auto tile=[&](string key,string title,string hint,int symbol,bool plugin=false){
        auto star=find(fav.begin(),fav.end(),title);
        if(stars&&star==fav.end())return;
        if(!query.empty()&&lower(title+" "+hint).find(query)==wstring::npos)return;
        int col=count++%2;
        origin={base.x+col*412*k,base.y+bottom[col]*k};
        I::PushID(key.c_str());
        ImDrawListSplitter layers;layers.Split(dl,2);layers.SetCurrentChannel(dl,1);
        auto pluginIt=find(mods.begin(),mods.end(),key);
        bool enabled=plugin?pluginIt!=mods.end():on(key=="enabled"?state:settings,key.c_str());
        const float header=page==Hud?90.f:96.f;
        bool click=hit("switch",0,0,394,header);
        bool hover=I::IsItemHovered();
        bool open=expanded.count(key)!=0;
        if(I::IsItemClicked(ImGuiMouseButton_Right)){
            if(open)expanded.erase(key);else expanded.insert(key);
            open=!open;
        }
        if(click){
            if(plugin){
                if(enabled)mods.erase(pluginIt);else mods.push_back(key);
                dirty=true;
            }else if(key=="enabled")action="hud";
            else{settings[key]=!enabled;dirty=true;}
        }
        if(click&&on(settings,"alerts"))notify(title+(enabled?" · выкл.":" · вкл."));
        if(hover)I::SetMouseCursor(ImGuiMouseCursor_Hand);
        icon(symbol,32,34,enabled?accent:muted);
        text(60,33,title,29,white,true,236);
        text(22,page==Hud?65:70,hint,22,muted,false,352);
        chevron(300,33,open);pill(323,18,enabled);
        float y=header;
        if(open){
            line(18,y,376,y,edge,1);y+=10;
            auto slider=[&](string label,const char* name,float lo,float hi){
                float v=num(settings,name);
                hit(name,12,y+21,370,27);
                if(I::IsItemActive()){
                    float t=clamp((I::GetIO().MousePos.x-at(22,0).x)/(350*k),0.f,1.f);
                    float next=round((lo+t*(hi-lo))*100)/100;
                    if(next!=v){settings[name]=v=next;dirty=true;}
                }
                char value[24];snprintf(value,sizeof(value),"%.2f",v);
                text(20,y+14,label,23);text(373-width(value,22,true),y+14,value,22,accent,true);
                float right=350*(v-lo)/(hi-lo);
                box(22,y+32,350,5,edge,2);box(22,y+32,right,5,accent,2);
                dl->AddCircleFilled(at(22+right,y+34),7*k,white,20);y+=48;
            };
            auto option=[&](string label,const char* name){
                bool value=on(settings,name);
                if(hit(name,15,y,360,48)){settings[name]=!value;dirty=true;}
                text(20,y+24,label,23);pill(317,y+9,value);y+=48;
            };
            auto full=[&](string label){bool clicked=button(label,18,y+3,358,44);y+=52;return clicked;};
            auto note=[&](string msg){text(19,y+18,msg,21,muted,false,356);y+=38;};
            if(plugin){
                note("Встроенный модуль");
                if(full("Проверить SHA-256"))action="verify";
            }else if(key=="enabled"){
                slider("Масштаб виджета","scale",.7f,2);
                slider("Непрозрачность","opacity",.2f,1);
                option("Компактный вид","compact");
                if(full("Переместить виджеты"))edit=true;
                if(full("Сбросить позицию HUD")){settings["x"]=24;settings["y"]=24;dirty=true;}
            }else if(key=="fps"){
                option("Подпись FPS","unit");
                note(val(state,"error").empty()?"Windows ETW":val(state,"error"));
                if(full("Дать доступ к ETW")){
                    if(enabled&&on(state,"enabled"))action="admin";else notify("Включите HUD и FPS");
                }
            }else if(key=="clipExport"){
                note("Автоэкспорт новых AVI в MP4");
                note("H.264 · исходный размер");
                int rates[]={3,5,8};
                for(int i=0;i<3;i++){
                    int rate=rates[i];
                    if(button(to_string(rate)+" Мбит/с",18+122*i,y,114,42,settings["bitrate"]==rate)){
                        settings["bitrate"]=rate;dirty=true;
                    }
                }
                y+=50;
                if(full("Экспорт последнего AVI"))action="exportLatest";
                if(full("Открыть папку"))action="replayFolder";
            }else if(key=="streamer"){
                note("Ник в HUD заменяется на Streamer");
                option("Скрывать трек","hideTrack");
                option("Приостановить RPC","hideRpc");
                note("Не скрывает чат Roblox");
            }else if(key=="stopwatch"){
                option("Показать в HUD","watchHud");
                if(full(on(state,"running")?"Пауза  ·  F6":"Старт  ·  F6")){
                    if(!enabled){settings[key]=true;dirty=true;}
                    action="watchToggle";
                }
                if(full("Отсечка  ·  F7")){
                    if(on(state,"running"))action="watchLap";else notify("Запустите секундомер");
                }
                if(full("Сбросить"))action="watchReset";
                note("Лучший круг  "+val(state,"best"));
                for(auto& lap:state["laps"])note(lap.get<string>());
            }else if(key=="player"&&on(settings,"streamer")){
                note("Ник скрыт · Streamer Mode");
            }else if(key=="player"){
                string value=val(settings,"nick");
                note("Пустое поле — автоопределение");
                if(input("nick",value,24,18,y,358)){settings["nick"]=value;dirty=true;}
                y+=55;
                if(full("Обновить ник"))action="name";
            }else if(key=="vignette"){
                slider("Затемнение краёв","shade",0,1);
                note("Работает без цветокоррекции");
            }else if(key=="bars"){
                slider("Доля высоты экрана","barHeight",.02f,.25f);
                note("Сверху и снизу · HUD поверх");
            }else if(key=="quickShot"){
                note("F4 · снимок окна Roblox");
                note("PNG без оверлея и фильтров");
                if(full("Открыть папку"))action="shotFolder";
            }else if(key=="eco"){
                option("Захват повтора · 12 FPS","ecoCapture");
                option("Пауза Bloom и Motion Blur","ecoEffects");
                note("Настройки эффектов сохранятся");
            }else if(key=="replay"){
                note("Буфер · последние секунды");
                for(int i=0;i<3;i++){
                    int duration=15<<i;
                    if(button(to_string(duration)+" с",18+122*i,y,114,42,settings["replaySeconds"]==duration)){
                        settings["replaySeconds"]=duration;dirty=true;
                    }
                }
                y+=50;
                note(on(settings,"eco")&&on(settings,"ecoCapture")?"Захват 12 FPS · файл 24 FPS":"До 720p · 24 FPS · без звука");
                if(full("Сохранить повтор  ·  F8")){
                    if(enabled)action="saveReplay";else notify("Включите Instant Replay");
                }
                if(full("Открыть папку"))action="replayFolder";
            }else if(key=="keys"){
                slider("Размер клавиш","keyScale",.65f,1.6f);
                if(full("Переместить виджеты"))edit=true;
                if(full("Сбросить позицию")){settings["keyX"]=24;settings["keyY"]=112;dirty=true;}
            }else if(key=="cross"){
                aim(at(197,y+30),k*.8f);y+=65;
                const char* labels[]={"Крест","Круг","Точка"};
                for(int i=0;i<3;i++)if(button(labels[i],18+122*i,y,114,42,settings["shape"]==i)){
                    settings["shape"]=i;dirty=true;
                }
                y+=43;option("Точка в центре","dot");
                ImVec4 c=I::ColorConvertU32ToFloat4(hex(val(settings,"aimColor")));
                I::SetCursorScreenPos(at(18,y));I::SetNextItemWidth(358*k);
                if(I::ColorEdit3("aim",&c.x,ImGuiColorEditFlags_DisplayHex|ImGuiColorEditFlags_NoLabel)){
                    char code[10];snprintf(code,sizeof(code),"%02X%02X%02X",(int)round(c.x*255),(int)round(c.y*255),(int)round(c.z*255));
                    settings["aimColor"]=code;dirty=true;
                }
                y+=49;
                slider("Размер","length",1,24);slider("Толщина","stroke",1,6);slider("Отступ","gap",0,16);
            }else if(key=="graphics"){
                const char* labels[]={"Естественный","Кино","Чёткость","Без эффектов"};
                const double profiles[][5]={{1.04,1.10,1.06,.1,.28},{1.09,1.18,.88,.34,.14},{1.01,1.12,1,0,.64},{1,1,1,0,0}};
                const char* names[]={"gamma","contrast","saturation","warmth","sharpness"};
                for(int i=0;i<4;i++){
                    bool selected=true;
                    for(int j=0;j<5;j++)selected&=abs(num(settings,names[j])-profiles[i][j])<.001;
                    if(button(labels[i],18+182*(i%2),y+48*(i/2),176,42,selected)){
                        for(int j=0;j<5;j++)settings[names[j]]=profiles[i][j];
                        if(i==3)for(auto name:{"bloom","grain","blur"})settings[name]=0;
                        dirty=true;
                    }
                }
                y+=102;
                slider("Гамма","gamma",.7f,1.5f);slider("Контраст","contrast",.7f,1.35f);
                slider("Насыщенность","saturation",0,1.5f);slider("Теплота","warmth",-1,1);
                slider("Резкость","sharpness",0,1);
            }else if(key=="effects"){
                note(on(settings,"eco")&&on(settings,"ecoEffects")?"Eco · Bloom и Blur на паузе":"Требуется цветокоррекция");
                slider("Bloom","bloom",0,1);slider("Film Grain","grain",0,1);slider("Motion Blur","blur",0,1);
            }else if(key=="ping")note("ICMP до www.roblox.com");
            else if(key=="graph")note("История последних 80 замеров");
            else if(key=="session")note("Время с начала сеанса Roblox");
            if(full(star==fav.end()?"В избранное":"Убрать из избранного")){
                if(star==fav.end())fav.push_back(title);else fav.erase(star);
                dirty=true;
            }
            y+=10;
        }
        layers.SetCurrentChannel(dl,0);
        box(0,0,394,y,hover?raised:card,15,open?accent:edge);
        layers.Merge(dl);I::PopID();bottom[col]+=y+(page==Hud?12:16);
    };
    if(page==Hud){
        tile("enabled","HUD","Размер и положение виджета",0);
        tile("fps","FPS",val(state,"error").empty()?"Частота кадров":val(state,"error"),1);
        tile("keys","Keystrokes","WASD, мышь и CPS",11);
        tile("player","Player",val(state,"nick").empty()?"Игровой ник":val(state,"nick"),2);
        tile("ping","Ping","Отклик сайта Roblox",7);
        tile("graph","График FPS","История кадров",1);
        tile("session","Время сессии",val(state,"session"),10);
    }else if(page==Visual){
        tile("graphics","Цветокоррекция",val(state,"filterError").empty()?"Профили и цвет":val(state,"filterError"),3);
        tile("cross","Прицел","Форма, цвет и размер",5);
        tile("effects","Эффекты","Bloom, Film Grain, Motion Blur",1);
        tile("vignette","Vignette","Затемнение краёв",5);
        tile("bars","Cinematic Bars","Кинополосы",0);
    }else{
        tile("replay","Instant Replay",val(state,"replayStatus"),12);
        tile("clipExport","Clip Export","AVI → MP4 · "+to_string(settings.at("bitrate").get<int>())+" Мбит/с",12);
        tile("streamer","Streamer Mode","Приватность HUD и Discord",2);
        tile("stopwatch","Stopwatch",val(state,"watch")+"  ·  F6 / F7",10);
        tile("quickShot","Quick Screenshot","F4 · снимок в PNG",1);
        tile("eco","Eco Mode","Оптимизация записи и эффектов",9);
        for(auto& n:state["available"]){
            string name=n.get<string>();tile(name,name,"Встроенный модуль",4,true);
        }
    }
    origin=base;rowY=max(bottom[0],bottom[1]);
    if(!count)text(15,48,stars?"Нет избранных функций в разделе":"Нет совпадений",26,muted);
}
void Interface::preferences(){
    float scale=num(settings,"menuScale");
    row("Масштаб меню","Размер игровых виджетов не меняется",385);
    auto setScale=[&](float v){settings["menuScale"]=clamp(v,.5f,1.5f);dirty=true;};
    if(button("-",431,12,52))setScale(scale-.05f);
    text(500,35,to_string((int)round(scale*100))+" %",25,accent,true);
    if(button("+",586,12,52))setScale(scale+.05f);
    if(button("Сброс",653,12,116))setScale(2.f/3);
    color("Акцент","tint");color("Фон меню и HUD","baseColor");
    row("Стандартная тема");
    if(button("Сбросить",619,rowY-66)){settings["tint"]="A9CBDD";settings["baseColor"]="0B0B0B";dirty=true;}
    toggle("Уведомления","alerts","Подтверждения переключений");
    toggle("Discord RPC","discord",val(state,"status").c_str());
    toggle("Автозагрузка","startup","Ожидать Roblox при входе в Windows","startup");
    toggle("Локальная пересборка","update","Для доверенной папки с исходниками","update");
}
void Interface::music(){
    box(0,0,800,400,card,18,edge);
    for(int i=-18;i<=18;i++){
        float height=8+abs(cos(i*.62f))*64*(1-abs(i)/19.f);
        box(396+16*i,107-height/2,7,height,accent,4);
    }
    string track=val(state,"track");
    if(track.empty())track="Поиск активного плеера…";
    float sz=min(31.f,31*736/max(1.f,width(track,31,true)));
    text(400-width(track,sz,true)/2,197,track,sz,white,true);
    if(button("Назад",95,278,167,60))action="previous";
    if(button("Пуск / пауза",280,278,240,60,true))action="play";
    if(button("Вперёд",538,278,167,60))action="next";
    rowY=418;row("Медиасеанс Windows","Управление активным плеером");
    if(button("Обновить",611,rowY-66,154))action="refresh";
}
void Interface::panel(){
    const char* titles[]={"HUD","Visual","Utils","Music Player","Настройки"};
    auto screen=I::GetIO().DisplaySize;
    float fit=min(screen.x/1280,screen.y/852);
    k=min(fit,min(1.f,fit)*num(settings,"menuScale"));
    origin={(screen.x-1192*k)/2,(screen.y-760*k)/2};
    auto& style=I::GetStyle();
    I::GetIO().FontGlobalScale=k;
    style.FramePadding=sizeOf(12,10);style.ScrollbarSize=8*k;
    style.FrameRounding=9*k;style.WindowPadding={0,0};
    style.Colors[ImGuiCol_FrameBg]=I::ColorConvertU32ToFloat4(raised);
    style.Colors[ImGuiCol_ScrollbarBg]={0,0,0,0};
    box(0,0,1192,760,bg,22,IM_COL32(77,80,85,255));
    line(315,0,315,760,edge,1);line(0,104,1192,104,edge,1);
    dl->AddImage(logo,at(28,38),at(78,67));
    text(91,52,"PrismStrap",39,white,true);
    auto select=[&](int target){
        page=target;stars=false;search[0]=0;
        if(page==Music)action="refresh";
    };
    auto nav=[&](int target,float y,int symbol,bool nested=false){
        float x=nested?51:20;
        bool managerRow=target==-1;
        string label=managerRow?"Module Manager":titles[target];
        bool selected=managerRow?(!manager&&(page==Visual||page==Utils)):page==target;
        if(hit(label.c_str(),x,y,295-x,65)){
            if(managerRow){manager=!manager;if(manager&&page!=Visual&&page!=Utils)select(Visual);}
            else select(target);
        }
        if(selected||I::IsItemHovered())box(x,y,295-x,65,selected?raised:card,13);
        icon(symbol,x+30,y+32,selected?accent:muted);
        text(x+56,y+32,label,managerRow?24:27,selected?accent:white,selected);
        if(managerRow)chevron(271,y+32,manager);
    };
    nav(Hud,135,0);nav(-1,205,4);
    slide=clamp(slide+(manager?1:-1)*I::GetIO().DeltaTime*7,0.f,1.f);
    float extra=140*slide;
    if(extra>0){
        I::PushClipRect(at(20,274),at(300,274+extra),true);
        line(43,281,43,401,edge);
        nav(Visual,275,3,true);nav(Utils,345,9,true);
        I::PopClipRect();
    }
    nav(Music,275+extra,8);nav(Settings,345+extra,9);
    text(35,656,"PrismStrap  "+val(state,"build"),22,muted);
    dl->AddCircleFilled(at(43,707),7*k,IM_COL32(111,227,187,255));
    text(65,707,"Roblox активен",25,white,true);
    text(350,52,titles[page],42,white,true);
    bool catalog=page<=Utils;
    if(catalog){
        string query=search;
        if(input("search",query,32,621,30,225))strcpy_s(search,query.c_str());
        if(query.empty()&&!I::IsItemActive())text(636,52,"Поиск",23,muted);
        if(button("Избранное",860,29,157,46,stars))stars=!stars;
    }
    if(hit("minimize",1042,24,58,56))action="hide";
    line(1057,52,1083,52,white,3);
    if(hit("exit",1110,24,58,56))quit=true;
    line(1129,42,1149,62,white,3);line(1149,42,1129,62,white,3);
    float top=page==Settings?116:136;
    if(page==Hud){grid(350,122,806,106);widgets(true);top=248;}
    auto save=origin;
    I::SetCursorScreenPos(at(350,top));
    I::PushID(page);
    I::BeginChild("rows",sizeOf(824,661-top),0,ImGuiWindowFlags_NoBackground);
    dl=I::GetWindowDrawList();origin=I::GetWindowPos();origin.y-=I::GetScrollY();rowY=0;
    if(catalog)cards();else if(page==Music)music();else preferences();
    I::SetCursorScreenPos(at(0,rowY));I::Dummy({1,1});
    I::EndChild();I::PopID();origin=save;dl=I::GetWindowDrawList();
    line(315,674,1192,674,edge,1);
    if(I::GetTime()<until)text(350,715,toast,23,accent,true,570);
    else text(350,715,catalog?"ЛКМ  ·  Вкл / выкл      ПКМ  ·  Настройки":"Right Shift  ·  Меню",23,muted);
    if(button("Скрыть меню",943,690,213,50))action="hide";
}
