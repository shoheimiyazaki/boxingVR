-- 飛び込みを読む（g2）: 同じ教育どうしは同じ距離で同時に飛び込み、互いの首を同じ瞬間に斬って相打ちになる（g1 の関門・動画）。
-- 相手の飛び込みの距離（lr.lunge）のすぐ外で止まり（入らない）、相手の体が急に迫ったら（closing の山）下がって飛び込みを空振りさせ、
-- 迫りが止んだら教育のボット（rules）に任せて返させる。既定は rules で、割り込みは連続の点数と pick だけで決める。
local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local function sigmoid(x) return 1 / (1 + math.exp(-x)) end

local surge = 0       -- 相手の迫りの覚え（closing の山を時定数 lr.tau で減らす）
local lastTime = 0

return {
  interval = p("lr.interval", 0.03),
  decide = function(s)
    local dt = math.max(s.time - lastTime, 0)
    lastTime = s.time
    surge = math.max(s.closing, surge * math.exp(-dt / p("lr.tau", 0.25)))

    local lunge = p("lr.lunge", 2.6)                                          -- 相手が飛び込み始める胸と胸の距離 [m]
    local inside = sigmoid((lunge + p("lr.margin", 0.15) - s.distance) / p("lr.soft", 0.08)) -- 飛び込みの距離へ入っている度合い
    local rushing = sigmoid((surge - p("lr.rush", 1.5)) / p("lr.rushSoft", 0.3)) -- 相手の体が急に迫っている度合い
    local room = math.clamp(s.edge / p("lr.room", 1.0), 0, 1)                  -- 後ろに下がれる余地

    local scores = {}
    scores.rules = p("lr.rules", 0.0) + p("lr.busy", 3.0) * s.busy
    -- 入らない: 相手が迫っていないのに飛び込みの距離へ入りかけたら、すぐ外へ戻る
    scores.back = p("lr.backBias", -1.0) + p("lr.backInside", 3.0) * inside * (1 - rushing) * room - p("lr.backBusy", 4.0) * s.busy
    -- 外す: 相手が飛び込んできたら下がる
    scores.evade = p("lr.evadeBias", -1.5) + p("lr.evadeRush", 4.0) * rushing * room - p("lr.evadeBusy", 4.0) * s.busy

    local choice = pick(scores, p("lr.temperature", 0.15))
    if choice == "back" then return move(-p("lr.backSpeed", 0.6), 0) end
    if choice == "evade" then return retreat() end
    return rules()
  end,
}
