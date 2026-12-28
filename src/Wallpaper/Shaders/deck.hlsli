// Где что лежит в «Виниле». Вид строго сверху, вертушка по мотивам Beogram 4000c. Общее для запекания (tools/room) и для шейдера обоев: сдвинул тут - перепечь.
// Единица - 8 см, стол z = 0, камера смотрит прямо в него, вверх по экрану - дальний край.
static const float3 EYE = float3(0, 0, 9);
static const float LENS = .80, SHIFT = 0;
float3 ray(float2 q) { return float3(q.x * LENS, q.y * LENS, -1.); }
float2 seen(float3 p) { p -= EYE; return p.xy / (-p.z * LENS); }

static const float2 DECK = float2(.75, .06), DECK_H = float2(2.90, 2.26);
static const float TOP = .72;                           // верх алюминия
static const float3 DISC = float3(-.09, -.10, .98);      // середина верха пластинки
static const float DISC_R = 1.78, LABEL_R = .59;
static const float ARM_Y = 1.90;                       // от середины пластинки до паза тонармов
static const float ARM_AT = 1.30, ARM_Z = 1.16;        // где стоит игла на запечённой картинке тонармов и высота их верха

static const float3 COVER = float3(-4.33, 1.06, .06); static const float COVER_H = 1.32;
static const float3 STACK = float3(5.86, -.95, .22); static const float STACK_H = 1.32;
static const float2 STACK_X = float2(.9903, .1392);
static const float PRINT = .42;                         // белизна мест, куда ложатся обложки
