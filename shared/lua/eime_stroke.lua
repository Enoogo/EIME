-- Search the current Rime menu without changing the pinyin or its ordering.
-- Only positions cross the session property boundary, never candidate text.
local M = {}
local stroke

local function search(ctx, key)
  if key ~= "_eime_stroke_query" then return end
  local prefix, first, count = ctx:get_property(key):match("^([hspnz]+) (%d+) (%d+)$")
  if not prefix or ctx.composition:empty() then return end
  local segment = ctx.composition:back()
  local index, limit = tonumber(first), tonumber(count)
  local stop = index + 384
  local pattern = " " .. prefix
  local hits = {}
  stroke = stroke or ReverseLookup("stroke")
  while #hits < limit and (index < stop or #hits == 0) do
    local candidate = segment:get_candidate_at(index)
    if not candidate then
      index = -1
      break
    end
    local text = candidate.text
    if #text > 0 then
      local ch = text:sub(utf8.offset(text, -1))
      -- Alternate stroke orders in stroke.reverse.bin are space-separated.
      if (" " .. stroke:lookup(ch)):find(pattern, 1, true) then
        hits[#hits + 1] = index
      end
    end
    index = index + 1
  end
  ctx:set_property("_eime_stroke_hits", index .. " " .. table.concat(hits, " "))
end

function M.init(env)
  env.listener = env.engine.context.property_update_notifier:connect(search)
end

function M.fini(env)
  env.listener:disconnect()
end

-- This listener has no key bindings. Leave normal editing to the schema.
function M.func() return 2 end

return M
