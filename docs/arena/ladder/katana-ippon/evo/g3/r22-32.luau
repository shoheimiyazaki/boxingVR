-- 間合いの外から先に打つ（g3）: 同じ教育どうしは同じ距離で同時に飛び込んで相打ちになる。
-- 相手が入るより遠い距離（rs.distance）に入った瞬間に、届きの長い技（rs.tech 番目の技）を先に出す。それ以外は教育のボット（rules）。
local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

return {
  interval = p("rs.interval", 0.03),
  decide = function(s)
    local d = p("rs.distance", 3.0)
    if s.busy < 0.5 and s.distance <= d and s.distance > d - p("rs.band", 0.3) then
      local i = math.clamp(math.floor(p("rs.tech", 1) + 0.5), 1, #techniques)
      return strike(techniques[i])
    end
    return rules()
  end,
}
