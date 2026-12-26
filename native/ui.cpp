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
}
void Interface::notify(string msg){toast=msg;until=I::GetTime()+3;}
void Interface::toggle(const char* label,const char* key,const char* hint,const char* command){
    bool checked=on(command?state:settings,key);
    float y=rowY;row(label,hint,660);
    bool click=hit(key,690,y,95,70);
    box(708,y+19,61,32,checked?accent:IM_COL32(66,66,66,255),16);
    dl->AddCircleFilled(at(724+(checked?29:0),y+35),13*k,white,32);
    if(click){
        if(!strcmp(key,"discord")&&!checked&&val(settings,"discordId").size()<17){notify("Проверьте Application ID");return;}
        if(command)action=command;
        else{settings[key]=!checked;dirty=true;}
        if(on(settings,"alerts"))notify(string(label)+(checked?" · выкл.":" · вкл."));
    }
}
void Interface::slider(const char* label,const char* key,float min,float max){
    float y=rowY+25;
    if(page!=4&&page!=5)box(0,rowY,790,50,card,11,edge);
    text(22,y,label,23,white,false,236);
    float value=num(settings,key);
    hit(key,257,rowY+3,433,44);
    if(I::IsItemActive()){
        float fraction=clamp((I::GetIO().MousePos.x-at(266,0).x)/(415*k),0.f,1.f);
        float next=round((min+fraction*(max-min))*100)/100;
        if(next!=value){settings[key]=value=next;dirty=true;}
    }
    float right=266+415*(value-min)/(max-min);
    box(266,y-2.5f,415,5,edge,2.5f);
    box(266,y-2.5f,right-266,5,accent,2.5f);
    dl->AddCircleFilled(at(right,y),k*(I::IsItemHovered()?10.f:8.f),white,24);
    char number[32];snprintf(number,sizeof(number),"%.2f",value);
    text(766-width(number,22,true),y,number,22,accent,true);
    rowY+=page==4||page==5?50:58;
}
void Interface::field(const char* label,const char* key,const char* hint,int limit){
    float y=rowY;row(label,hint,419);string v=val(settings,key);
    bool discord=!strcmp(key,"discordId");
    if(input(key,v,limit,456,y+13,310,discord?(on(settings,"discord")?ImGuiInputTextFlags_ReadOnly:ImGuiInputTextFlags_CharsDecimal):0)){
        if(discord&&v.find_first_not_of("0123456789")!=string::npos)return;
        settings[key]=v;dirty=true;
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
void Interface::tabs(const char** items,int& selected){
    for(int i=0;i<4;i++)if(button(items[i],357+i*202,126,192,50,i==selected)){
        selected=i;if(page==6&&i==2)action="refresh";
    }
}
void Interface::options(){
    if(page==0){
        toggle("HUD","enabled","Показывать поверх активного окна Roblox","hud");
        toggle("Keystrokes","keys","WASD, пробел, ЛКМ и ПКМ");
        row("Перемещение","Перетащите виджеты и нажмите «Готово»");
        if(button("Переместить",593,rowY-66,172))edit=true;
        slider("Размер клавиш","keyScale",.65f,1.6f);
        toggle("Ping","ping","ICMP до www.roblox.com");
        toggle("График FPS","graph");
        toggle("Время сессии","session");
        row("Сброс позиции");
        if(button("HUD",458,rowY-66)){settings["x"]=24;settings["y"]=24;dirty=true;}
        if(button("Keystrokes",610,rowY-66,154)){
            settings["keyX"]=24;settings["keyY"]=112;settings["keyScale"]=1;dirty=true;
        }
    }else if(page==1){
        toggle("Счётчик FPS","fps");toggle("Подпись FPS","unit");
        row("Windows ETW",val(state,"error").empty()?"Доступ для счётчика FPS":val(state,"error"));
        if(button("Дать доступ",594,rowY-66,172)){
            if(on(settings,"fps")&&on(state,"enabled"))action="admin";else notify("Включите HUD и FPS");
        }
    }else if(page==2){
        toggle("Показывать ник","player");
        field("Свой ник","nick","Оставьте пустым для автоопределения",24);
        row("Roblox",val(state,"nick").empty()?"Ник не найден":val(state,"nick"));
        if(button("Обновить",630,rowY-66))action="name";
    }else{
        row("Акцент");int i=0;
        for(auto c:{"A9CBDD","83E4D2","B8A0FF","FFD393"}){
            float x=504+i*67.f;
            if(hit(c,x,rowY-66,47,47)){settings["tint"]=c;settings["color"]=i;dirty=true;}
            box(x,rowY-66,47,47,hex(c),10,c==val(settings,"tint")?white:0);i++;
        }
        slider("Масштаб","scale",.7f,2);slider("Непрозрачность","opacity",.2f,1);
        toggle("Компактный вид","compact");
    }
}
void Interface::modules(){
    if(module==0||module==3){
        string detail=val(state,"filterError");
        toggle("Цветокоррекция","graphics",detail.empty()?"Обработка окна Roblox через Direct3D 11":detail.c_str());
        if(module==0){
            const char* labels[]={"Естественный","Кино","Чёткость","Без эффектов"};
            const double profiles[][5]={{1.04,1.10,1.06,.1,.28},{1.09,1.18,.88,.34,.14},{1.01,1.12,1,0,.64},{1,1,1,0,0}};
            const char* keys[]={"gamma","contrast","saturation","warmth","sharpness"};
            for(int i=0;i<4;i++){
                bool selected=true;
                for(int j=0;j<5;j++)selected&=abs(num(settings,keys[j])-profiles[i][j])<.001;
                if(button(labels[i],i*199.f,rowY,191,46,selected)){
                    for(int j=0;j<5;j++)settings[keys[j]]=profiles[i][j];
                    if(i==3)for(auto key:{"bloom","grain","blur"})settings[key]=0;
                    dirty=true;
                }
            }
            rowY+=61;box(0,rowY,790,264,card,11,edge);rowY+=7;
            slider("Гамма","gamma",.7f,1.5f);slider("Контраст","contrast",.7f,1.35f);
            slider("Насыщенность","saturation",0,1.5f);slider("Теплота","warmth",-1,1);
            slider("Резкость","sharpness",0,1);
        }else{
            box(0,rowY,790,164,card,11,edge);rowY+=7;
            slider("Bloom","bloom",0,1);slider("Film Grain","grain",0,1);slider("Motion Blur","blur",0,1);
        }
    }else if(module==1){
        toggle("Discord Rich Presence","discord",val(state,"status").c_str());
        field("Application ID","discordId","Только ID приложения, без токена",20);
        row("Играет в Roblox","PrismStrap HUD  ·  время сеанса");
        text(5,rowY+17,"Нужен Discord для Windows. Игровой ник и сервер не передаются.",20,muted);
    }else{
        row("Встроенные модули","Проверка SHA-256 модулей");
        if(button("Проверить",581,rowY-66,185))action="verify";
        auto& enabled=settings["modules"];
        for(auto& n:state["available"]){
            string name=n.get<string>();row(name);I::PushID(name.c_str());
            auto it=find(enabled.begin(),enabled.end(),n);
            if(button(it==enabled.end()?"Включить":"Выключить",581,rowY-66,185)){
                if(it==enabled.end())enabled.push_back(n);else enabled.erase(it);
                dirty=true;
            }
            I::PopID();
        }
    }
}
void Interface::hub(){
    if(center==0){
        string query=search;
        if(input("##search",query,32,0,0,447))strcpy_s(search,query.c_str());
        if(query.empty()&&!I::IsItemActive())text(14,22,"Поиск модулей",21,muted);
        if(button("Избранное",466,0,178,44,stars))stars=!stars;
        if(button("Все",655,0,130,44)){stars=false;search[0]=0;}
        rowY=56;
        auto& fav=settings["favorites"];
        auto lower=[](string t){
            wstring w(t.size(),0);
            w.resize(MultiByteToWideChar(CP_UTF8,0,t.data(),(int)t.size(),w.data(),(int)t.size()));
            CharLowerBuffW(w.data(),(DWORD)w.size());return w;
        };
        auto add=[&](string name,int p,int m=0){
            auto it=find(fav.begin(),fav.end(),name);
            bool yes=it!=fav.end();
            if((stars&&!yes)||lower(name).find(lower(query))==wstring::npos)return;
            I::PushID(name.c_str());row(name);
            if(hit("favorite",514,rowY-68,60,50)){
                if(yes)fav.erase(it);else fav.push_back(name);dirty=true;
            }
            ImVec2 points[10];
            for(int i=0;i<10;i++){
                float a=i*.628319f-1.5708f,r=i%2?7.f:15.f;
                points[i]=at(544+cos(a)*r,rowY-43+sin(a)*r);
            }
            if(yes)dl->AddConcavePolyFilled(points,10,accent);else dl->AddPolyline(points,10,muted,ImDrawFlags_Closed,2*k);
            if(button("Открыть",595,rowY-66,168)){page=p;module=m;}
            I::PopID();
        };
        add("FPS · счётчик",1);add("График FPS",0);add("Keystrokes · WASD",0);
        add("Время сессии",0);add("Прицел · Crosshair",5);add("Графика",4);
        add("Bloom · Film Grain · Motion Blur",4,3);add("Discord RPC",4,1);
        add("Ping",0);add("Ник игрока",2);add("Внешний вид",3);
        for(auto& n:state["available"])add(n.get<string>(),4,2);
        if(rowY==56)text(5,97,stars?"Отметьте модуль звездой":"Нет совпадений",23,muted);
    }else if(center==1){
        color("Акцент","tint");color("Фон меню и HUD","baseColor");
        row("Стандартная тема");
        if(button("Сбросить",619,rowY-66)){settings["tint"]="A9CBDD";settings["baseColor"]="0B0B0B";dirty=true;}
    }else if(center==2){
        row("Текущий медиасеанс",val(state,"track"),573);
        if(button("Обновить",611,rowY-66,154))action="refresh";
        if(button("Назад",0,rowY,243))action="previous";
        if(button("Пуск / пауза",255,rowY,277))action="play";
        if(button("Вперёд",544,rowY,243))action="next";
        rowY+=55;
    }else{
        toggle("Уведомления","alerts","Подтверждения переключений в меню");
        toggle("Запуск вместе с Roblox","startup","Ожидать игру при входе в Windows","startup");
        toggle("Локальное автообновление","update","Только в доверенной папке исходников","update");
    }
}
void Interface::crosshair(){
    for(int i=0;i<2;i++){
        const char* key=i?"dot":"cross";float x=193.f*i;
        text(x,26,i?"Точка":"Прицел",23);
        bool checked=on(settings,key);
        if(hit(key,x+94,4,70,44)){settings[key]=!checked;dirty=true;}
        box(x+95,10,61,32,checked?accent:edge,16);
        dl->AddCircleFilled(at(x+111+(checked?29:0),26),13*k,white,32);
    }
    text(406,26,"Цвет",23);
    ImVec4 c=I::ColorConvertU32ToFloat4(hex(val(settings,"aimColor")));
    I::SetCursorScreenPos(at(480,4));I::SetNextItemWidth(290*k);
    if(I::ColorEdit3("aim",&c.x,ImGuiColorEditFlags_DisplayHex|ImGuiColorEditFlags_NoLabel)){
        char code[10];snprintf(code,sizeof(code),"%02X%02X%02X",(int)round(c.x*255),(int)round(c.y*255),(int)round(c.z*255));
        settings["aimColor"]=code;dirty=true;
    }
    rowY=65;
    const char* shapes[]={"Крест","Круг","Точка"};
    for(int i=0;i<3;i++)if(button(shapes[i],266.f*i,rowY,257,46,settings["shape"]==i)){
        settings["shape"]=i;dirty=true;
    }
    rowY+=66;box(0,rowY,790,178,card,11,edge);rowY+=14;
    slider("Размер","length",1,24);slider("Толщина","stroke",1,6);slider("Отступ","gap",0,16);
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
    if(preview)origin={save.x+757*old-dim.x/2,save.y+203*old-dim.y/2};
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
void Interface::panel(){
    const char* titles[]={"HUD","FPS","Player","Appearance","Module Manager","Crosshair","Центр"};
    const char* subtitles[]={"Размещение и видимость","Частота кадров Roblox","Игровой никнейм","Цвет и размер HUD","Графика, статус Discord и локальные расширения","Редактор прицела","Поиск, избранное и настройки"};
    auto screen=I::GetIO().DisplaySize;
    k=min({1.f,screen.x/1280,screen.y/852});origin={(screen.x-1192*k)/2,(screen.y-760*k)/2};
    I::GetIO().FontGlobalScale=k;
    auto& style=I::GetStyle();
    style.FramePadding=sizeOf(12,10);style.ScrollbarSize=8*k;style.GrabMinSize=17*k;
    style.FrameRounding=9*k;style.GrabRounding=9*k;style.WindowPadding={0,0};
    style.Colors[ImGuiCol_FrameBg]=I::ColorConvertU32ToFloat4(raised);
    style.Colors[ImGuiCol_SliderGrab]=style.Colors[ImGuiCol_CheckMark]=I::ColorConvertU32ToFloat4(accent);
    style.Colors[ImGuiCol_ScrollbarBg]={0,0,0,0};
    box(0,0,1192,760,bg,16,IM_COL32(85,85,85,255));
    text(39,53,"PrismStrap",42,white,true);
    for(int i=0;i<7;i++){
        int y=119+i*72;
        I::PushID(i);
        if(hit("page",24,y,279,65))page=i;
        if(page==i||I::IsItemHovered())box(24,y,279,65,page==i?IM_COL32(32,32,32,255):card,13,edge);
        icon(i,58,y+33,page==i?accent:white);text(98,y+33,titles[i],25,white,page==i,201);
        I::PopID();
    }
    text(356,46,titles[page],49,white,true);
    text(357,86,subtitles[page],24,muted);
    if(hit("minimize",1058,26,50,48))action="hide";
    line(1071,50,1095,50,white,2.6f);
    if(hit("exit",1117,26,50,48))quit=true;
    line(1131,40,1151,60,white,2.6f);line(1151,40,1131,60,white,2.6f);
    string error=val(state,"error");
    dl->AddCircleFilled(at(42,681),6.5f*k,error.empty()?IM_COL32(115,224,175,255):IM_COL32(255,198,66,255));
    text(58,681,error.empty()?"Roblox активен":error,22,white,true,260);
    text(35,710,error.empty()?to_string(state["fps"].get<int>())+" FPS  ·  DXGI":"FPS — Дать доступ",21,muted);
    if(I::GetTime()<until)text(32,633,toast,18,accent,true,309);
    float top=307;
    if(page<=3){grid(357,126,800,155);widgets(true);}
    else if(page==5){grid(357,122,800,112);aim(at(757,178),k);top=249;}
    else{
        const char* a[]={"Графика","Discord RPC","DLL-модули","Эффекты"};
        const char* b[]={"Модули","Темы","Музыка","Система"};
        if(page==4)tabs(a,module);else tabs(b,center);top=202;
    }
    ImVec2 save=origin;
    I::SetCursorScreenPos(at(357,top));
    I::PushID(100*page+(page==4?module:page==6?center:0));
    I::BeginChild("rows",sizeOf(803,619-top),0,ImGuiWindowFlags_NoBackground);
    dl=I::GetWindowDrawList();origin=I::GetWindowPos();origin.y-=I::GetScrollY();rowY=0;
    if(page==4)modules();else if(page==5)crosshair();else if(page==6)hub();else options();
    I::SetCursorScreenPos(at(0,rowY));I::Dummy({1,1});
    I::EndChild();I::PopID();origin=save;dl=I::GetWindowDrawList();
    box(357,641,120,48,raised,10,edge);text(369,665,"RightShift",22,white,true);
    text(495,665,"Меню",22);
    if(hit("hide",915,636,242,62))action="hide";
    box(915,636,242,62,I::IsItemHovered()?edge:raised,12,edge);
    icon(0,948,666,white);text(985,667,"Скрыть меню",24,white,true);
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
    if(menu&&!wasMenu&&!val(state,"error").empty())page=1;
    wasMenu=menu;
    if(menu&&I::IsKeyPressed(ImGuiKey_Escape,false)){if(edit)edit=false;else action="hide";}
    if(menu&&!edit)panel();
    else if(edit||on(state,"enabled")){
        if(on(settings,"cross")&&!edit)aim({screen.x/2,screen.y/2},1);
        k=1;origin={};widgets(false);
        if(on(settings,"keys"))keys();
        if(edit){
            k=1;origin={};if(button("Готово",screen.x/2-82,screen.y-76,164,50,true))edit=false;
        }
    }
    I::End();
}
