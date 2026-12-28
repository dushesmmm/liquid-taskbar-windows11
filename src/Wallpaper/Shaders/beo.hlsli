// Где что висит в «BeoSound». Размеры сняты с фото BeoSound 9000. Общее для запекания (tools/room) и для шейдера обоев: сдвинул тут - перепечь.
// Единица - 10 см, стена z = 0, камера смотрит прямо в неё.
static const float3 EYE = float3(0, 0, 10);
static const float LENS = .72, SHIFT = 0;
float3 ray(float2 q) { return float3(q.x * LENS, q.y * LENS, -1.); }
float2 seen(float3 p) { p -= EYE; return p.xy / (-p.z * LENS); }

static const float MID = .62;                            // середина стекла по высоте
static const float2 GLASS_H = float2(4.8, 1.15); static const float GLASS_Z = .86;
static const float2 PLATE_H = float2(4.55, 1.12); static const float PLATE_Z = .52;    // алюминий за стеклом
static const float3 BAR = float3(0, .915, .80); static const float3 BAR_H = float3(4.22, .215, .16);     // чёрная планка с дисплеем, высоты от MID
static const float3 RIBS = float3(0, 1.60, .75); static const float3 RIBS_H = float3(4.22, .42, .50);
static const float CD_R = .60, CD_0 = -3.25, CD_STEP = 1.30, CD_Y = -.26, CD_Z = .60, WELL_R = .69;
static const float PRINT = .42;
