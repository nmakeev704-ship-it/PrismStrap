#pragma once
#include <windows.h>
#include <imgui.h>
#include <nlohmann/json.hpp>
#include <string>
#include <set>
using Json=nlohmann::json;
struct Interface {
    Json state,settings;
    ImFont *regular=nullptr,*bold=nullptr;
    ImTextureID logo=0;
    enum Page { Hud, Visual, Utils, Music, Settings };
    int page=Hud;
    bool manager=false;
    float slide=0;
    std::set<std::string> expanded;
    bool edit=false,dirty=false,quit=false,stars=false,wasMenu=false;
    std::string action,toast,replayToast;
    double until=0,replayUntil=0;
    char search[130]{};
    void receive(const wchar_t*);
    void draw(bool menu);
    void panel();
    void widgets(bool preview);
    void keys();
    void aim(ImVec2 center,float scale);
    void cards();
    void preferences();
    void music();
    void notify(std::string msg);
    void toggle(const char* label,const char* key,const char* hint="",const char* command=nullptr);
    void color(const char* label,const char* key);
};
