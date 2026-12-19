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
    unsigned long long rng = 0; // rand() の状態（splitmix64。整数だけなのでプラットフォームで同じ）
    std::string name;           // strike(name) の技の名前（decide の結果）
    double interval = 0;        // 判断の拍子 [s]（0 = 毎フレーム）。スクリプトが { decide = ..., interval = 0.15 } を返したとき
};

// decide の結果の種類（ホストの LuauBrain.Outcome と同じ番号）。
constexpr int KindRules = 1;  // rules(sense): 教科書と教育のボットの行動
constexpr int KindRaw = 2;    // 数の配列: 生の層（FighterCommand の数）
constexpr int KindStrike = 3; // strike(name): 次の技をこれに
constexpr int KindHold = 4;   // hold(): 新しく打たず、構えて守る
constexpr int KindMove = 5;   // move(forward, right): 新しく打たず、足だけ脳が決める

// 行動を作る関数（スクリプトから呼ぶ）。全局を読みだけにする前に、Luau で定義する。
const char* Prelude = R"lua(
rules = function() return { kind = 1 } end
strike = function(name)
  if type(name) ~= "string" then error("strike(name): name must be a technique name (string)") end
  return { kind = 3, name = name }
end
hold = function() return { kind = 4 } end
move = function(forward, right) return { kind = 5, forward or 0, right or 0 } end
approach = function() return move(1, 0) end
retreat = function() return move(-1, 0) end
circle = function(side) return move(0, side or 1) end
-- guess(action, on): この判断の行動に「見込みの守りを使うか」を添える（on が false なら使わない、省けば使う）。
-- 添えない行動は教育の値（SwordDefense.Guess）のまま。材料は sense.guessTime と sense.escapeTime。
guess = function(action, on)
  if type(action) ~= "table" then error("guess(action, on): action must be rules(), strike(name), hold() or move(f, r)") end
  action.guess = (on ~= false)
  return action
end
-- 連続の関数の部品（docs/plans/POLICY_FIELD_DESIGN.md）
-- linear(sense, w): w の各欄の重み × sense の同じ名前の値の和 + w.bias（sense に無い名前は 0）
linear = function(s, w)
  local total = w.bias or 0
  for k, c in w do
    if k ~= "bias" then total += c * (s[k] or 0) end
  end
  return total
end
-- pick(scores, temperature): 点数の表（名前 → 点）から softmax の確率で 1 つ引く（rand()、名前の順で数える: 決定的）
pick = function(scores, temperature)
  local t = temperature or 1
  local names = {}
  for k in scores do table.insert(names, k) end
  table.sort(names)
  local top = -math.huge
  for _, k in names do if scores[k] > top then top = scores[k] end end
  local total = 0
  local weights = {}
  for i, k in names do
    local w = if t <= 0 then (if scores[k] == top then 1 else 0) else math.exp((scores[k] - top) / t)
    weights[i] = w
    total += w
  end
  local r = rand() * total
  for i, k in names do
    r -= weights[i]
    if r < 0 then return k end
  end
  return names[#names]
end
)lua";

Brain* Of(lua_State* L)
{
    return static_cast<Brain*>(lua_getthreaddata(lua_mainthread(L)));
}

// rand(): 0 以上 1 未満。ボットの種から始まる splitmix64（ホストが種を渡す）。
int Rand(lua_State* L)
{
    auto* b = Of(L);
    unsigned long long z = (b->rng += 0x9E3779B97F4A7C15ULL);
    z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9ULL;
    z = (z ^ (z >> 27)) * 0x94D049BB133111EBULL;
    z ^= z >> 31;
    lua_pushnumber(L, static_cast<double>(z >> 11) * (1.0 / 9007199254740992.0));
    return 1;
}

void Interrupt(lua_State* L, int gc)
{
    if (gc >= 0)
    {
        return;
    }
    auto* b = Of(L);
    if (b != nullptr && b->budget > 0 && --b->left < 0)
    {
        luaL_errorL(L, "brain: instruction budget exceeded");
    }
}

// 名前（'\n' 区切り）と数から、全局の表を作る。
void SetTable(lua_State* L, const char* global, const char* names, const double* values, int count)
{
    std::string all = names != nullptr ? names : "";
    lua_createtable(L, 0, count);
    size_t start = 0;
    for (int i = 0; i < count; i++)
    {
        size_t end = all.find('\n', start);
        std::string one = all.substr(start, end == std::string::npos ? std::string::npos : end - start);
        lua_pushnumber(L, values[i]);
        lua_setfield(L, -2, one.c_str());
        start = end == std::string::npos ? all.size() : end + 1;
    }
    lua_setglobal(L, global);
}

bool Run(lua_State* L, const char* chunk, size_t length, const char* chunkName)
{
    size_t bytecodeSize = 0;
    char* bytecode = luau_compile(chunk, length, nullptr, &bytecodeSize);
    int loaded = luau_load(L, chunkName, bytecode, bytecodeSize, 0);
    std::free(bytecode);
    return loaded == 0 && lua_pcall(L, 0, 1, 0) == 0;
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

// 脳を作る: スクリプトを読み、`return function(sense) ... end` の関数を取っておく。fields = sense の欄の名前、techniques = 技の名前（どちらも '\n' 区切り）。
// seed = rand() の種（ボットの種から。試合の決定性 §1.6）。
BRAIN_API void* brain_new(const char* source, int length, const char* fields, const char* techniques, unsigned long long seed, long long budget,
    const char* paramNames, const double* paramValues, int paramCount, const char* rangeNames, const double* rangeValues, int rangeCount, char* error, int errorSize)
{
    auto* b = new Brain();
    b->budget = budget;
    b->rng = seed;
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
    lua_pushcfunction(L, Rand, "rand");
    lua_setglobal(L, "rand");
    Run(L, Prelude, std::strlen(Prelude), "=prelude");
    lua_pop(L, 1);
    // 技の名前の配列 techniques（教科書と教育で使える技）
    {
        std::string all = techniques != nullptr ? techniques : "";
        lua_newtable(L);
        int i = 1;
        size_t start = 0;
        while (!all.empty() && start <= all.size())
        {
            size_t end = all.find('\n', start);
            std::string one = all.substr(start, end == std::string::npos ? std::string::npos : end - start);
            lua_pushlstring(L, one.c_str(), one.size());
            lua_rawseti(L, -2, i++);
            if (end == std::string::npos)
            {
                break;
            }
            start = end + 1;
        }
        lua_setglobal(L, "techniques");
    }
    // params（目録の mind.params: 教育として鍛える数）と ranges（技の間合い [m]）
    SetTable(L, "params", paramNames, paramValues, paramCount);
    SetTable(L, "ranges", rangeNames, rangeValues, rangeCount);
    luaL_sandbox(L);
    lua_callbacks(L)->interrupt = Interrupt;

    b->left = b->budget;
    if (!Run(L, source, static_cast<size_t>(length), "=brain"))
    {
        Copy(error, errorSize, lua_tostring(L, -1) ? lua_tostring(L, -1) : "brain: load failed");
        lua_close(L);
        delete b;
        return nullptr;
    }
    if (lua_istable(L, -1))
    {
        // { decide = function(sense) ... end, interval = 0.15 }
        lua_getfield(L, -1, "interval");
        b->interval = lua_isnumber(L, -1) ? lua_tonumber(L, -1) : 0;
        lua_pop(L, 1);
        lua_getfield(L, -1, "decide");
        lua_remove(L, -2);
    }
    if (!lua_isfunction(L, -1) || !(b->interval >= 0 && b->interval <= 5))
    {
        Copy(error, errorSize, "brain: the script must return a function(sense) or { decide = function(sense), interval = 0..5 }");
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

// 1 回の判断: sense の値を表へ書いて decide(sense) を呼ぶ。返り値は種類（KindRules・KindRaw・KindStrike・KindHold・KindMove）、誤りは −1。
// KindRaw は数を out へ（個数は *count）、KindStrike は技の名前を name へ。*guess は行動に添えた見込みの守り（guess(action, on)）: 1 = 使う・0 = 使わない・−1 = 添えていない。
BRAIN_API int brain_decide(void* handle, const double* values, double* out, int outSize, int* count, char* name, int nameSize, int* guess, char* error, int errorSize)
{
    auto* b = static_cast<Brain*>(handle);
    lua_State* L = b->L;
    *count = 0;
    *guess = -1;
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
    int result = -1;
    if (lua_istable(L, -1))
    {
        lua_getfield(L, -1, "kind");
        int kind = lua_isnumber(L, -1) ? static_cast<int>(lua_tointeger(L, -1)) : 0;
        lua_pop(L, 1);
        lua_getfield(L, -1, "guess");
        if (lua_isboolean(L, -1))
        {
            *guess = lua_toboolean(L, -1) ? 1 : 0;
        }
        lua_pop(L, 1);
        if (kind == KindRules || kind == KindHold)
        {
            result = kind;
        }
        else if (kind == KindMove)
        {
            for (int i = 0; i < 2 && i < outSize; i++)
            {
                lua_rawgeti(L, -1, i + 1);
                out[i] = lua_tonumber(L, -1);
                lua_pop(L, 1);
            }
            *count = 2;
            result = KindMove;
        }
        else if (kind == KindStrike)
        {
            lua_getfield(L, -1, "name");
            Copy(name, nameSize, lua_tostring(L, -1) ? lua_tostring(L, -1) : "");
            lua_pop(L, 1);
            result = KindStrike;
        }
        else
        {
            int n = lua_objlen(L, -1);
            n = n < outSize ? n : outSize;
            for (int i = 0; i < n; i++)
            {
                lua_rawgeti(L, -1, i + 1);
                out[i] = lua_tonumber(L, -1);
                lua_pop(L, 1);
            }
            *count = n;
            result = n > 0 ? KindRaw : -1;
        }
    }
    if (result < 0)
    {
        Copy(error, errorSize, "brain: decide must return rules(), strike(name), hold(), move(f, r) or an array of numbers");
    }
    lua_pop(L, 1);
    return result;
}

// 判断の拍子 [s]（0 = 毎フレーム）。
BRAIN_API double brain_interval(void* handle)
{
    return static_cast<Brain*>(handle)->interval;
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
