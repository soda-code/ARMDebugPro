/* 器件库按需加载：首屏仅拉取 catalog.json，选中器件族后再异步加载 families/<id>.json 并缓存。 */
import { mkReg } from "./svd_reg_factory.js";

const CATALOG_URL = new URL("../data/catalog.json", import.meta.url);
const familyUrl = (id) => new URL(`../data/families/${id}.json`, import.meta.url);

let _catalog = [];
let _catalogPromise = null;
// 仅保留当前器件族 JSON：切换芯片族后释放旧族引用，避免多个 140~240 KB 的对象树常驻 V8 堆
let _currentFamilyId = "";
let _currentFamilyPromise = null;

export async function loadCatalog() {
  if (!_catalogPromise) {
    _catalogPromise = fetch(CATALOG_URL)
      .then(r => { if (!r.ok) throw new Error(`catalog.json HTTP ${r.status}`); return r.json(); })
      .then(j => { _catalog = Array.isArray(j && j.devices) ? j.devices : []; return _catalog; })
      .catch(err => { _catalogPromise = null; throw err; });
  }
  return _catalogPromise;
}

export function getCatalog() { return _catalog; }

export async function loadFamily(familyId) {
  const id = familyId || "stm32h7";
  if (_currentFamilyId === id && _currentFamilyPromise) return _currentFamilyPromise;

  const p = fetch(familyUrl(id)).then(r => {
    if (!r.ok) throw new Error(`families/${id}.json HTTP ${r.status}`);
    return r.json();
  });
  _currentFamilyId = id;
  _currentFamilyPromise = p;
  try {
    return await p;
  } catch (e) {
    if (_currentFamilyPromise === p) {
      _currentFamilyId = "";
      _currentFamilyPromise = null;
    }
    throw e;
  }
}

export const SVD_FAMILY_RULES = [
  { re: /^STM32H7/i, family: "stm32h7" },
  { re: /^STM32(H5|U5|L5|WB|WL)/i, family: "stm32h5" },
  { re: /^STM32G4/i, family: "stm32g4" },
  { re: /^STM32(F0|G0|L0)/i, family: "stm32f0" },
  { re: /^STM32(F4|F7|L4)/i, family: "stm32f4" },
  { re: /^STM32/i, family: "stm32f1" },
  { re: /^GD32/i, family: "gd32" },
  { re: /^nRF/i, family: "nrf" },
  { re: /^LPC/i, family: "lpc" },
  { re: /^MK/i, family: "kinetis" },
  { re: /^(MIMXRT|MCX)/i, family: "imxrt" },
  { re: /^(ATSAM|SAM|PIC32)/i, family: "sam" },
  { re: /^(TM4C|MSP|CC)/i, family: "ti" },
  { re: /^R7FA/i, family: "renesas" },
  { re: /^(XMC|CY8C)/i, family: "infineon" },
  { re: /^EF/i, family: "silabs" }
];

export function resolveFamily(deviceName) {
  const name = String(deviceName || "");
  for (const r of SVD_FAMILY_RULES) {
    if (r.re.test(name)) return r.family;
  }
  return "stm32h7";
}

// ===== STM32H7R/H7S 权威外设地址表（RM0477 Rev 7 Table 7 + CMSIS stm32h7r7xx.h）=====
// 区域：APB1 0x4000_0000 / AHB1 0x4002_0000 / APB2 0x4200_0000 / AHB2 0x4800_0000 /
//       AHB3 0x4802_0000 / APB5 0x5000_0000 / AHB5 0x5200_0000 / APB4 0x5800_0000 /
//       AHB4 0x5802_0000 / DEBUG 0x5C00_0000
// 与 H743 相比：APB2 整段搬到 0x4200_0000；另有若干外设偏移/总线归属不同（逐项以本表为准）。
const H7RS_MAP = {
  // APB1
  TIM2: "0x40000000", TIM3: "0x40000400", TIM4: "0x40000800", TIM5: "0x40000C00",
  TIM6: "0x40001000", TIM7: "0x40001400", TIM12: "0x40001800", TIM13: "0x40001C00", TIM14: "0x40002000",
  LPTIM1: "0x40002400", WWDG: "0x40002C00",
  SPI2: "0x40003800", SPI3: "0x40003C00",
  USART2: "0x40004400", USART3: "0x40004800", UART4: "0x40004C00", UART5: "0x40005000",
  I2C1: "0x40005400", I2C2: "0x40005800", I2C3: "0x40005C00", CEC: "0x40006C00",
  FDCAN1: "0x4000A000", FDCAN2: "0x4000A400",
  // AHB1
  GPDMA1: "0x40021000", ADC1: "0x40022000", ADC2: "0x40022100", ETH: "0x40028000",
  USB_OTG_FS: "0x40080000",
  // APB2
  TIM1: "0x42000000", USART1: "0x42001000", SPI1: "0x42003000", SPI4: "0x42003400",
  TIM15: "0x42004000", TIM16: "0x42004400", TIM17: "0x42004800", SPI5: "0x42005000",
  SAI1: "0x42005800", SAI2: "0x42005C00",
  // AHB2
  PSSI: "0x48000400", SDMMC2: "0x48002400", CORDIC: "0x48004400",
  // AHB3
  RNG: "0x48020000", HASH: "0x48020400", CRYP: "0x48020800", PKA: "0x48022000",
  // APB5
  LTDC: "0x50001000", DCMIPP: "0x50002000",
  // AHB5
  DMA2D: "0x52001000", JPEG: "0x52003000", SDMMC1: "0x52007000", GPU2D: "0x52014000",
  // APB4
  EXTI: "0x58000000", SYSCFG: "0x58000400", LPUART1: "0x58000C00", SPI6: "0x58001400",
  LPTIM2: "0x58002400", VREFBUF: "0x58003C00", RTC: "0x58004000", TAMP: "0x58004400",
  IWDG: "0x58004800", DTS: "0x58006800", CRC: "0x58024C00",
  // AHB4
  GPIOA: "0x58020000", GPIOB: "0x58020400", GPIOC: "0x58020800", GPIOD: "0x58020C00",
  GPIOE: "0x58021000", GPIOF: "0x58021400", GPIOG: "0x58021800", GPIOH: "0x58021C00",
  GPIOM: "0x58023000", GPION: "0x58023400", GPIOO: "0x58023800", GPIOP: "0x58023C00",
  RCC: "0x58024400", PWR: "0x58024800",
  // DEBUG
  DBGMCU: "0x5C001000",
  // 内核组件（Cortex-M7 固定地址）
  CoreDebug: "0xE000EDF0", DWT: "0xE0001000", FPU: "0xE000EF30", ITM: "0xE0000000"
};

// H743 模板里有、RM0477 Table 7 里没有的外设：H7R/S 已移除，不能继续沿用 H743 地址
// （实板实测这些 H743 地址读回 0xAAAAAAAA = 总线未映射）
const H7RS_ABSENT = ["BDMA", "COMP", "DAC", "DCMI", "DFSDM1", "DMA1", "DMA2", "DMAMUX1", "FMAC", "MDMA", "OPAMP"];

// 族库缺失但 H7R/S 实有的外设 → 克隆同构外设的寄存器集（偏移与位域完全一致）
const H7RS_CLONE = {
  USART2: "USART1", USART3: "USART1", UART4: "USART1", UART5: "USART1",
  SPI2: "SPI1", SPI4: "SPI1", SPI5: "SPI1", SPI6: "SPI1",
  I2C2: "I2C1", I2C3: "I2C1",
  TIM2: "TIM1", TIM3: "TIM1", TIM4: "TIM1", TIM5: "TIM1", TIM6: "TIM1", TIM7: "TIM1",
  TIM12: "TIM1", TIM13: "TIM1", TIM14: "TIM1", TIM15: "TIM1", TIM16: "TIM1", TIM17: "TIM1",
  FDCAN2: "FDCAN1", SDMMC2: "SDMMC1", ADC2: "ADC1", SAI2: "SAI1",
  GPIOG: "GPIOA", GPIOH: "GPIOA", GPIOM: "GPIOA", GPION: "GPIOA", GPIOO: "GPIOA", GPIOP: "GPIOA"
};

// 族库完全没有、但 H7R/S 实有的基础上看门狗（寄存器少且规整，直接内置）
// WWDG 实测 0x40002C00 读得 0x7F = CR 复位值，可确认地址
const H7RS_EXTRA = [
  { name: "WWDG", base: "0x40002C00", regs: [
    mkReg("CR", "0x00", 0x0000007F, 0x0000007F, "RW", [
      { name: "T", bit: 0, width: 7, desc: "看门狗计数器值", enums: {} },
      { name: "WDGA", bit: 7, width: 1, desc: "窗口看门狗激活", enums: { 0: "未激活", 1: "已激活" } }
    ]),
    mkReg("CFR", "0x04", 0x0000007F, 0x0000007F, "RW", []),
    mkReg("SR", "0x08", 0x00000000, 0x00000000, "RW", [])
  ]},
  { name: "IWDG", base: "0x58004800", regs: [
    mkReg("KR", "0x00", 0x00000000, 0x00000000, "RW", []),
    mkReg("PR", "0x04", 0x00000000, 0x00000000, "RW", []),
    mkReg("RLR", "0x08", 0x00000FFF, 0x00000FFF, "RW", []),
    mkReg("SR", "0x0C", 0x00000000, 0x00000000, "RW", []),
    mkReg("WINR", "0x10", 0x00000FFF, 0x00000FFF, "RW", [])
  ]}
];

// 生成 H7R/S 的外设清单：以 H7RS_MAP 为准（族库里没有的 H743 地址一律不带入），
// 并对每个外设深拷贝 regs，避免读写值污染被多个器件共享的族模板。
function buildH7rsPeripherals(basePeripherals) {
  const src = Array.isArray(basePeripherals) ? basePeripherals : [];
  const byName = {};
  src.forEach(function (p) { if (p && p.name) byName[p.name] = p; });

  const cloneRegs = function (regs) {
    return (regs || []).map(function (r) {
      const c = Object.assign({}, r);
      if (Array.isArray(r.fields)) c.fields = r.fields.map(function (f) { return Object.assign({}, f); });
      if (r.enums && typeof r.enums === "object") c.enums = Object.assign({}, r.enums);
      return c;
    });
  };

  const out = [];
  const seen = {};

  src.forEach(function (p) {
    if (!p || !p.name || seen[p.name]) return;
    if (H7RS_ABSENT.indexOf(p.name) >= 0) return;
    const addr = H7RS_MAP[p.name];
    if (!addr) return;   // 表里没有 → 不展示，避免出现疑似地址
    out.push(Object.assign({}, p, { base: addr, regs: cloneRegs(p.regs) }));
    seen[p.name] = true;
  });

  Object.keys(H7RS_CLONE).forEach(function (name) {
    if (seen[name]) return;
    const addr = H7RS_MAP[name];
    const tpl = byName[H7RS_CLONE[name]];
    if (!addr || !tpl) return;
    out.push({
      name: name,
      base: addr,
      clockState: "已关闭",
      pinned: false,
      regs: cloneRegs(tpl.regs)
    });
    seen[name] = true;
  });

  H7RS_EXTRA.forEach(function (x) {
    if (!x || seen[x.name]) return;
    out.push({ name: x.name, base: x.base, clockState: "已关闭", pinned: false, regs: cloneRegs(x.regs) });
    seen[x.name] = true;
  });

  return out;
}

export async function resolveDeviceProfile(deviceName, extraDevices) {
  const name = String(deviceName || "");
  const catalog = await loadCatalog();
  let family = "";
  let matched = false;
  for (const r of SVD_FAMILY_RULES) {
    if (r.re.test(name)) { family = r.family; matched = true; break; }
  }
  if (!matched) {
    const pool = Array.isArray(extraDevices) ? catalog.concat(extraDevices) : catalog;
    const dev = pool.find(d => d && d.device === name);
    const core = dev ? String(dev.core || "") : "";
    if (dev && /^STMicroelectronics$/i.test(dev.vendor)) {
      if (/M0\+/.test(core)) { family = "stm32f0"; matched = true; }
      else if (/M4/.test(core)) { family = "stm32f4"; matched = true; }
    }
  }
  if (!family) family = "stm32h7";
  let fam;
  try {
    fam = await loadFamily(family);
  } catch (e) {
    family = "stm32h7";
    matched = false;
    fam = await loadFamily("stm32h7");
  }
  const isH7RS = family === "stm32h7" && /^STM32H7[RS]/i.test(name);
  const peripherals = isH7RS ? buildH7rsPeripherals(fam.peripherals) : fam.peripherals;
  return {
    device: name,
    family,
    svd: isH7RS ? "STM32H7R7.svd" : fam.svd,
    peripherals,
    matched,
    h7rs: isH7RS
  };
}
