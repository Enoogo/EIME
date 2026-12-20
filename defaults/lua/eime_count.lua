-- Only the server knows the counters. No file, IPC or network access in the translator.
local function show(input, seg, env)
  if input ~= "ii" then return end
  local context = env.engine.context
  local text = context:get_property("eime_summary")
  if text and text ~= "" then
    yield(Candidate("stat", seg.start, seg._end, text, context:get_property("eime_since")))
  end
end
return show
