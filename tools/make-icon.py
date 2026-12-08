from PIL import Image, ImageDraw

SIZE = 256
BLUE = (11, 99, 206, 255)
WHITE = (255, 255, 255, 240)

image = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
draw = ImageDraw.Draw(image)
draw.rounded_rectangle([0, 0, SIZE - 1, SIZE - 1], radius=56, fill=BLUE)

cx = cy = SIZE / 2
radius = SIZE * 0.30

blade = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
blade_draw = ImageDraw.Draw(blade)
blade_draw.ellipse(
    [cx - radius * 0.42, cy - radius * 1.55, cx + radius * 0.42, cy + radius * 0.05],
    fill=WHITE,
)

for angle in (0, 90, 180, 270):
    image = Image.alpha_composite(image, blade.rotate(angle, center=(cx, cy), resample=Image.BICUBIC))

draw = ImageDraw.Draw(image)
hub = SIZE * 0.085
draw.ellipse([cx - hub, cy - hub, cx + hub, cy + hub], fill=BLUE)

import os
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
image.save(os.path.join(ROOT, "src", "FanControl.App", "app.ico"),
           sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
image.save(os.path.join(ROOT, "artifacts", "icon-preview.png"))
print("ok")
