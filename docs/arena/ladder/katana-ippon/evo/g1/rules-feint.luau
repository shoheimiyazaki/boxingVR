-- 誘い + rules: 基本は rules()。ときどき（rand で低い率）半歩入って（approach）すぐ戻る（retreat）動きで
-- 相手の打ちを誘い、あとは rules に任せる。位相の記憶: 0=平常、(0,1)=入る、[1,2)=戻る。
-- 相手の刃がすでに近いときは誘わない（点数で減点）。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local interval = p("fe.interval", 0.05)
local phase = 0 -- 誘いの進み。0 = 誘っていない、0..1 入る、1..2 戻る

return {
  interval = interval,
  decide = function(s)
    local near = math.exp(-math.max(s.bladeDistance, 0.05) / p("fe.nearScale", 1.0))
    local inRange = math.exp(-math.abs(s.distance - p("fe.range", 2.0)) / p("fe.rangeScale", 1.0)) -- 誘う間合いに居る度合い
    local active = if phase > 0 then 1 else 0

    if active == 0 then
      -- 始めるかの連続の点数 + 乱数（低い率）
      local startScore = p("fe.start.bias", -3.0) + p("fe.start.range", 1.5) * inRange
        - p("fe.start.near", 2.0) * near - p("fe.start.busy", 4.0) * s.busy
      local r = rand()
      local scores = { rules = 0, start = startScore + p("fe.start.noise", 1.0) * (r - 0.5) }
      if pick(scores, p("fe.temperature", 0.3)) == "start" then phase = 0.001 end
    end

    local out = rules()
    if phase > 0 then
      phase = phase + interval / p("fe.duration", 0.25) -- 1 区間あたりの時間
      -- 入る区間と戻る区間を連続の重みで選ぶ（位相 1 の前後）
      local inW = math.clamp(1 - phase, 0, 1)
      local backW = math.clamp(phase - 1, 0, 1) + (if phase >= 1 then 0.5 else 0)
      local scores = { rules = 0.2, approach = 2.0 * inW, retreat = 2.0 * backW }
      local choice = pick(scores, p("fe.step.temperature", 0.2))
      if choice == "approach" then out = approach()
      elseif choice == "retreat" then out = retreat() end
      if phase >= 2 then phase = 0 end
    end
    return out
  end,
}
