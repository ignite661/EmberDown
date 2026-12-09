-- Aseprite CLI 脚本：读取 JSON manifest，自动构建真正的多图层多帧 .aseprite 工程文件
local manifestPath = app.params["manifest"]
if not manifestPath then
  error("Missing --script-param manifest=...")
end

local f = io.open(manifestPath, "r")
if not f then
  error("Cannot open manifest: " .. manifestPath)
end
local content = f:read("*a")
f:close()

local data = json.decode(content)
local spr = Sprite(data.width, data.height, ColorMode.RGB)
spr.frames[1].duration = data.duration_sec

for i = 2, data.frames do
  local fr = spr:newEmptyFrame()
  fr.duration = data.duration_sec
end

local firstLayer = spr.layers[1]
for idx, linfo in ipairs(data.layers) do
  local layer
  if idx == 1 then
    layer = firstLayer
  else
    layer = spr:newLayer()
  end
  layer.name = linfo.name

  for fidx, imgPath in ipairs(linfo.files) do
    local img = Image{ fromFile = imgPath }
    if img then
      spr:newCel(layer, fidx, img, Point(0, 0))
    end
  end
end

spr:saveAs(data.out_ase)
spr:close()
