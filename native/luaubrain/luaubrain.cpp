// ファイターの脳（Luau）を .NET から呼ぶ層。Luau の API をそのまま出さず、脳に要る 4 つの関数だけを C の名前で出す。
// 決まり（docs/plans/LUAU_BRAIN_PLAN.md）: 時計・乱数・入出力を渡さない（os・math.random を外し、sandbox で全局を読みだけに）、
// 命令の予算（割り込みの回数）を越えたら止める、JIT（codegen）は使わない（プラットフォームで結果を揃えるため）。
#include "lua.h"
#include "lualib.h"
#include "luacode.h"
#include <cstring>
#include <cstdlib>
#include <string>

#if defined(_WIN32)
#define BRAIN_API extern "C" __declspec(dllexport)
#else
#define BRAIN_API extern "C" __attribute__((visibility("default")))
#endif

namespace
{
struct Brain
{
    lua_State* L = nullptr;
    int decide = LUA_NOREF;  // スクリプトが返した関数 decide(sense)
    int sense = LUA_NOREF;   // 毎回中身を書き直して渡す表
    int fieldCount = 0;
    std::string* names = nullptr;
    long long budget = 0;    // 1 回の decide で許す割り込みの回数
    long long left = 0;
    std::string error;
};

constexpr int RulesToken = 1; // rules(sense) が返す印: ホストが教科書と教育のボットの行動を使う

void Interrupt(lua_State* L, int gc)
{
    if (gc >= 0)
    {
        return;
    }
    auto* b = static_cast<Brain*>(lua_getthreaddata(lua_mainthread(L)));
    if (b != nullptr && b->budget > 0 && --b->left < 0)
    {
        luaL_errorL(L, "brain: instruction budget exceeded");
    }
}

int Rules(lua_State* L)
{
    lua_pushinteger(L, RulesToken);
    return 1;
}

void Copy(char* to, int size, const std::string& s)
{
    if (to != nullptr && size > 0)
    {
        std::strncpy(to, s.c_str(), size - 1);
        to[size - 1] = 0;
    }
}
}

// 脳を作る: スクリプトを読み、`return function(sense) ... end` の関数を取っておく。fields = sense の欄の名前（'\n' 区切り）。
BRAIN_API void* brain_new(const char* source, int length, const char* fields, long long budget, char* error, int errorSize)
{
    auto* b = new Brain();
    b->budget = budget;
    lua_State* L = luaL_newstate();
    b->L = L;
    lua_setthreaddata(L, b);
    luaL_openlibs(L);
    // 時計と乱数は渡さない（試合の決定性: CLAUDE.md §1.6）。
    lua_pushnil(L);
    lua_setglobal(L, "os");
    lua_getglobal(L, "math");
    lua_pushnil(L);
    lua_setfield(L, -2, "random");
    lua_pushnil(L);
    lua_setfield(L, -2, "randomseed");
    lua_pop(L, 1);
    lua_pushcfunction(L, Rules, "rules");
    lua_setglobal(L, "rules");
    luaL_sandbox(L);
    lua_callbacks(L)->interrupt = Interrupt;

    size_t bytecodeSize = 0;
    char* bytecode = luau_compile(source, static_cast<size_t>(length), nullptr, &bytecodeSize);
    int loaded = luau_load(L, "=brain", bytecode, bytecodeSize, 0);
    std::free(bytecode);
    b->left = b->budget;
    if (loaded != 0 || lua_pcall(L, 0, 1, 0) != 0)
    {
        Copy(error, errorSize, lua_tostring(L, -1) ? lua_tostring(L, -1) : "brain: load failed");
        lua_close(L);
        delete b;
        return nullptr;
    }
    if (!lua_isfunction(L, -1))
    {
        Copy(error, errorSize, "brain: the script must return a function(sense)");
        lua_close(L);
        delete b;
        return nullptr;
    }
    b->decide = lua_ref(L, -1);
    lua_pop(L, 1);

    // 欄の名前
    std::string all = fields != nullptr ? fields : "";
    int count = all.empty() ? 0 : 1;
    for (char c : all)
    {
        count += c == '\n' ? 1 : 0;
    }
    b->fieldCount = count;
    b->names = new std::string[count > 0 ? count : 1];
    size_t start = 0;
    for (int i = 0; i < count; i++)
    {
        size_t end = all.find('\n', start);
        b->names[i] = all.substr(start, end == std::string::npos ? std::string::npos : end - start);
        start = end + 1;
    }
    lua_createtable(L, 0, count);
    b->sense = lua_ref(L, -1);
    lua_pop(L, 1);
    return b;
}

// 1 回の判断: sense の値を表へ書いて decide(sense) を呼ぶ。返り値: rules の印なら 1、数の配列なら書いた個数を負にせず out へ（2 + 個数）、誤りは −1。
BRAIN_API int brain_decide(void* handle, const double* values, double* out, int outSize, char* error, int errorSize)
{
    auto* b = static_cast<Brain*>(handle);
    lua_State* L = b->L;
    lua_getref(L, b->decide);
    lua_getref(L, b->sense);
    for (int i = 0; i < b->fieldCount; i++)
    {
        lua_pushnumber(L, values[i]);
        lua_setfield(L, -2, b->names[i].c_str());
    }
    b->left = b->budget;
    if (lua_pcall(L, 1, 1, 0) != 0)
    {
        Copy(error, errorSize, lua_tostring(L, -1) ? lua_tostring(L, -1) : "brain: error");
        lua_pop(L, 1);
        return -1;
    }
    int result;
    if (lua_isnumber(L, -1) && lua_tointeger(L, -1) == RulesToken)
    {
        result = RulesToken;
    }
    else if (lua_istable(L, -1))
    {
        int n = lua_objlen(L, -1);
        n = n < outSize ? n : outSize;
        for (int i = 0; i < n; i++)
        {
            lua_rawgeti(L, -1, i + 1);
            out[i] = lua_tonumber(L, -1);
            lua_pop(L, 1);
        }
        result = 2 + n;
    }
    else
    {
        Copy(error, errorSize, "brain: decide must return rules(sense) or an array of numbers");
        result = -1;
    }
    lua_pop(L, 1);
    return result;
}

BRAIN_API void brain_free(void* handle)
{
    auto* b = static_cast<Brain*>(handle);
    if (b != nullptr)
    {
        lua_close(b->L);
        delete[] b->names;
        delete b;
    }
}
