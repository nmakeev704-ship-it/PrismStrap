#pragma once
#include <windows.h>
#include <imgui.h>
#include <nlohmann/json.hpp>
#include <string>
using Json=nlohmann::json;
struct Interface {
    Json state,settings;
    ImFont *regular=nullptr,*bold=nullptr;
    ImTextureID logo=0;
    int page=2,module=0,center=0;
    bool edit=false,dirty=false,quit=false,stars=false,wasMenu=false;
    std::string action,toast;
    double until=0;
    char search[130]{};
    void receive(const wchar_t*);
    void draw(bool menu);
    void panel();
    void widgets(bool preview);
    void keys();
    void aim(ImVec2 center,float scale);
    void options();
    void modules();
    void hub();
    void crosshair();
    void notify(std::string msg);
    void toggle(const char* label,const char* key,const char* hint="",const char* command=nullptr);
    void slider(const char* label,const char* key,float min,float max);
    void field(const char* label,const char* key,const char* hint,int limit);
    void color(const char* label,const char* key);
    void tabs(const char** items,int& selected);
};
