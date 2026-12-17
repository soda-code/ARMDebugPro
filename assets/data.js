/* ARMDebugPro V1.0.01.R Built-in Device Catalog (9 Vendors / 62 Devices), 14 SVD Families & Presets */
window.ARM_DATA = (function () {
  const DEVICE_CATALOG = [
    // STMicroelectronics (20)
    // STM32H7R7L8 = STM32H7R7L8H6H（正点原子 STM32H7R7 开发板主控）：64 KB bootflash + 620 KB SRAM，外挂 XSPI Flash 走 0x90000000
    { vendor: "STMicroelectronics", device: "STM32H7R7L8", core: "Cortex-M7", flash: "64 KB", sram: "620 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32H743VI", core: "Cortex-M7", flash: "2 MB", sram: "1 MB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32H745XI", core: "Cortex-M7 + M4", flash: "2 MB", sram: "1 MB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: true },
    { vendor: "STMicroelectronics", device: "STM32H750VB", core: "Cortex-M7", flash: "128 KB", sram: "1 MB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32H755ZI", core: "Cortex-M7 + M4", flash: "2 MB", sram: "1 MB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: true },
    { vendor: "STMicroelectronics", device: "STM32H563ZI", core: "Cortex-M33", flash: "2 MB", sram: "640 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32U575ZI", core: "Cortex-M33", flash: "2 MB", sram: "786 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32L562ZE", core: "Cortex-M33", flash: "512 KB", sram: "256 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32WB55RG", core: "Cortex-M4 + M0+", flash: "1 MB", sram: "256 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: true },
    { vendor: "STMicroelectronics", device: "STM32WL55JC", core: "Cortex-M4 + M0+", flash: "256 KB", sram: "64 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: true },
    { vendor: "STMicroelectronics", device: "STM32F407VG", core: "Cortex-M4", flash: "1 MB", sram: "192 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32F429ZI", core: "Cortex-M4", flash: "2 MB", sram: "256 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32F746ZG", core: "Cortex-M7", flash: "1 MB", sram: "320 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32G431CB", core: "Cortex-M4", flash: "128 KB", sram: "32 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32L476RG", core: "Cortex-M4", flash: "1 MB", sram: "128 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32F103C8", core: "Cortex-M3", flash: "64 KB", sram: "20 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32F103VE", core: "Cortex-M3", flash: "512 KB", sram: "64 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32F030F4", core: "Cortex-M0", flash: "16 KB", sram: "4 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32G031K8", core: "Cortex-M0+", flash: "64 KB", sram: "8 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "STMicroelectronics", device: "STM32L051K8", core: "Cortex-M0+", flash: "64 KB", sram: "8 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },

    // GigaDevice (5)
    { vendor: "GigaDevice", device: "GD32F470ZG", core: "Cortex-M4", flash: "1 MB", sram: "512 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "GigaDevice", device: "GD32F450ZI", core: "Cortex-M4", flash: "2 MB", sram: "512 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "GigaDevice", device: "GD32F303CC", core: "Cortex-M4", flash: "256 KB", sram: "48 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "GigaDevice", device: "GD32E230C8", core: "Cortex-M23", flash: "64 KB", sram: "8 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "GigaDevice", device: "GD32H759IM", core: "Cortex-M7", flash: "3840 KB", sram: "1 MB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },

    // Nordic (5)
    { vendor: "Nordic", device: "nRF52840_xxAA", core: "Cortex-M4", flash: "1 MB", sram: "256 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Nordic", device: "nRF52832_xxAA", core: "Cortex-M4", flash: "512 KB", sram: "64 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Nordic", device: "nRF52811_xxAA", core: "Cortex-M4", flash: "192 KB", sram: "24 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Nordic", device: "nRF5340_xxAA", core: "Cortex-M33 x2", flash: "1 MB", sram: "512 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: true },
    { vendor: "Nordic", device: "nRF54L15_xxAA", core: "Cortex-M33", flash: "1.5 MB", sram: "256 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },

    // NXP (10)
    { vendor: "NXP", device: "LPC55S69JBD100", core: "Cortex-M33 x2", flash: "640 KB", sram: "320 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: true },
    { vendor: "NXP", device: "LPC1768", core: "Cortex-M3", flash: "512 KB", sram: "64 KB", flashBase: "0x00000000", sramBase: "0x10000000", dualCore: false },
    { vendor: "NXP", device: "LPC845M301", core: "Cortex-M0+", flash: "64 KB", sram: "16 KB", flashBase: "0x00000000", sramBase: "0x10000000", dualCore: false },
    { vendor: "NXP", device: "MK64FN1M0VLL12", core: "Cortex-M4", flash: "1 MB", sram: "256 KB", flashBase: "0x00000000", sramBase: "0x1FFF0000", dualCore: false },
    { vendor: "NXP", device: "MIMXRT1062DVL6A", core: "Cortex-M7", flash: "Ext QSPI", sram: "1 MB", flashBase: "0x60000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "NXP", device: "MIMXRT1176DVMAA", core: "Cortex-M7 + M4", flash: "Ext QSPI", sram: "2 MB", flashBase: "0x30000000", sramBase: "0x20000000", dualCore: true },
    { vendor: "NXP", device: "MIMXRT1052DVL6B", core: "Cortex-M7", flash: "Ext QSPI", sram: "512 KB", flashBase: "0x60000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "NXP", device: "MIMXRT1011DAE5A", core: "Cortex-M7", flash: "Ext QSPI", sram: "128 KB", flashBase: "0x60000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "NXP", device: "MCXN947VDF", core: "Cortex-M33 x2", flash: "2 MB", sram: "512 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: true },
    { vendor: "NXP", device: "MCXA153VLH", core: "Cortex-M33", flash: "128 KB", sram: "32 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },

    // Microchip (6)
    { vendor: "Microchip", device: "ATSAMD51J19A", core: "Cortex-M4", flash: "512 KB", sram: "192 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Microchip", device: "ATSAMD21J18A", core: "Cortex-M0+", flash: "256 KB", sram: "32 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Microchip", device: "ATSAME70Q21B", core: "Cortex-M7", flash: "2 MB", sram: "384 KB", flashBase: "0x00400000", sramBase: "0x20400000", dualCore: false },
    { vendor: "Microchip", device: "ATSAMV71Q21B", core: "Cortex-M7", flash: "2 MB", sram: "384 KB", flashBase: "0x00400000", sramBase: "0x20400000", dualCore: false },
    { vendor: "Microchip", device: "PIC32MK1024GPK", core: "MIPS32", flash: "1 MB", sram: "256 KB", flashBase: "0x1D000000", sramBase: "0x00000000", dualCore: false },
    { vendor: "Microchip", device: "PIC32MZ2048EFH", core: "MIPS32", flash: "2 MB", sram: "512 KB", flashBase: "0x1D000000", sramBase: "0x00000000", dualCore: false },

    // Texas Instruments (5)
    { vendor: "Texas Instruments", device: "TM4C1294NCPDT", core: "Cortex-M4", flash: "1 MB", sram: "256 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Texas Instruments", device: "MSP432E401Y", core: "Cortex-M4", flash: "1 MB", sram: "256 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Texas Instruments", device: "MSPM0G3507", core: "Cortex-M0+", flash: "128 KB", sram: "32 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Texas Instruments", device: "CC2652R7", core: "Cortex-M4", flash: "704 KB", sram: "144 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Texas Instruments", device: "CC1352P7", core: "Cortex-M4", flash: "704 KB", sram: "144 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },

    // Renesas (4)
    { vendor: "Renesas", device: "R7FA4M1AB", core: "Cortex-M4", flash: "256 KB", sram: "32 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Renesas", device: "R7FA6M5BH", core: "Cortex-M33", flash: "2 MB", sram: "512 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Renesas", device: "R7FA8D1BH", core: "Cortex-M85", flash: "2 MB", sram: "1 MB", flashBase: "0x02000000", sramBase: "0x22000000", dualCore: false },
    { vendor: "Renesas", device: "R7FA2E1A9", core: "Cortex-M23", flash: "128 KB", sram: "16 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },

    // Infineon (4)
    { vendor: "Infineon", device: "XMC4700-F144", core: "Cortex-M4", flash: "2 MB", sram: "352 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Infineon", device: "XMC1404-Q048", core: "Cortex-M0", flash: "200 KB", sram: "16 KB", flashBase: "0x10001000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Infineon", device: "CY8C624ABZI", core: "Cortex-M4 + M0+", flash: "2 MB", sram: "1 MB", flashBase: "0x10000000", sramBase: "0x08000000", dualCore: true },
    { vendor: "Infineon", device: "XMC4500-F100", core: "Cortex-M4", flash: "1 MB", sram: "160 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },

    // Silicon Labs (3)
    { vendor: "Silicon Labs", device: "EFR32MG24B210F1536", core: "Cortex-M33", flash: "1.5 MB", sram: "256 KB", flashBase: "0x08000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Silicon Labs", device: "EFM32GG11B820F2048", core: "Cortex-M4", flash: "2 MB", sram: "512 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false },
    { vendor: "Silicon Labs", device: "EFR32BG22C224F512", core: "Cortex-M33", flash: "512 KB", sram: "32 KB", flashBase: "0x00000000", sramBase: "0x20000000", dualCore: false }
  ];

  const SVD_FAMILY_RULES = [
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

  function mkReg(name, offset, val, reset, access, fields) {
    return { name, offset, val, reset, access: access || "RW", fields: fields || [
      { name: "EN", bit: 0, width: 1, desc: "模块使能", enums: { 0: "禁用", 1: "使能" } },
      { name: "MODE", bit: 1, width: 2, desc: "工作模式", enums: { 0: "标准", 1: "快速", 2: "复用功能" } },
      { name: "IE", bit: 4, width: 1, desc: "中断使能", enums: { 0: "已屏蔽", 1: "使能" } }
    ]};
  }

  const SVD_FAMILIES = {
    stm32h7: { svd: "STM32H743.svd", peripherals: [
      { name: "TIM1", base: "0x40010000", clockState: "已使能", pinned: true, regs: [
        mkReg("CR1", "0x00", 0x00000081, 0x00000000, "RW", [
          { name: "CEN", bit: 0, width: 1, desc: "计数器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "UDIS", bit: 1, width: 1, desc: "更新禁用", enums: { 0: "UEV 使能", 1: "UEV 禁用" } },
          { name: "DIR", bit: 4, width: 1, desc: "方向", enums: { 0: "递增计数", 1: "递减计数" } },
          { name: "ARPE", bit: 7, width: 1, desc: "自动重载预装载", enums: { 0: "未缓冲", 1: "已缓冲" } }
        ]),
        mkReg("SR", "0x10", 0x0000001F, 0x00000000, "RC_W0"),
        mkReg("CNT", "0x24", 0x000018A4, 0x00000000, "RW"),
        mkReg("ARR", "0x2C", 0x00004800, 0x0000FFFF, "RW")
      ]},
      { name: "GPIOA", base: "0x58020000", clockState: "已使能", pinned: true, regs: [
        mkReg("MODER", "0x00", 0xABFFFFFF, 0xABFFFFFF, "RW"),
        mkReg("IDR", "0x10", 0x0000A512, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000020, 0x00000000, "RW")
      ]},
      { name: "RCC", base: "0x58024400", clockState: "已使能", pinned: true, regs: [
        mkReg("CR", "0x00", 0x03035035, 0x00000035, "RW"),
        mkReg("APB2ENR", "0xF0", 0x00000001, 0x00000000, "RW")
      ]},
      { name: "SPI3", base: "0x40003C00", clockState: "已关闭", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA1", base: "0x40020000", clockState: "已使能", pinned: false, regs: [
        mkReg("LISR", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("HISR", "0x04", 0x00000000, 0x00000000, "RO"),
        mkReg("S0CR", "0x10", 0x00000000, 0x00000000, "RW", [
          { name: "EN", bit: 0, width: 1, desc: "数据流使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "DMDIS", bit: 2, width: 1, desc: "直接模式禁用", enums: { 0: "使能", 1: "禁用" } },
          { name: "DIR", bit: 6, width: 2, desc: "数据传输方向", enums: { 0: "外设→存储器", 1: "存储器→外设", 2: "存储器→存储器" } },
          { name: "CIRC", bit: 8, width: 1, desc: "循环模式", enums: { 0: "正常", 1: "循环" } },
          { name: "PSIZE", bit: 11, width: 2, desc: "外设数据宽度", enums: { 0: "字节", 1: "半字", 2: "字" } },
          { name: "MSIZE", bit: 13, width: 2, desc: "存储器数据宽度", enums: { 0: "字节", 1: "半字", 2: "字" } },
          { name: "TCIE", bit: 4, width: 1, desc: "传输完成中断", enums: { 0: "禁用", 1: "使能" } }
        ]),
        mkReg("S0NDTR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("S0PAR", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("S0M0AR", "0x1C", 0x00000000, 0x00000000, "RW"),
        mkReg("S0M1AR", "0x20", 0x00000000, 0x00000000, "RW"),
        mkReg("S1CR", "0x28", 0x00000000, 0x00000000, "RW", [
          { name: "EN", bit: 0, width: 1, desc: "数据流使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "DIR", bit: 6, width: 2, desc: "数据传输方向", enums: { 0: "外设→存储器", 1: "存储器→外设", 2: "存储器→存储器" } }
        ]),
        mkReg("S1NDTR", "0x2C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA2", base: "0x40020400", clockState: "已使能", pinned: false, regs: [
        mkReg("LISR", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("HISR", "0x04", 0x00000000, 0x00000000, "RO"),
        mkReg("S0CR", "0x10", 0x00000000, 0x00000000, "RW", [
          { name: "EN", bit: 0, width: 1, desc: "数据流使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "CIRC", bit: 8, width: 1, desc: "循环模式", enums: { 0: "正常", 1: "循环" } }
        ]),
        mkReg("S0NDTR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("S0PAR", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("S0M0AR", "0x1C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMAMUX1", base: "0x40020800", clockState: "已使能", pinned: false, regs: [
        mkReg("CCR0", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "DMAREQ_ID", bit: 0, width: 7, desc: "DMA 请求源", enums: { 0: "无请求", 1: "TIM1_CH1", 2: "TIM1_CH2", 5: "SPI1_TX", 6: "SPI1_RX" } },
          { name: "SOE", bit: 8, width: 1, desc: "同步覆盖", enums: { 0: "禁用", 1: "使能" } },
          { name: "GE", bit: 16, width: 1, desc: "发生器使能", enums: { 0: "禁用", 1: "使能" } }
        ]),
        mkReg("CCR1", "0x04", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "USART1", base: "0x40011000", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "UE", bit: 0, width: 1, desc: "USART 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "RE", bit: 2, width: 1, desc: "接收器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TE", bit: 3, width: 1, desc: "发送器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "M0", bit: 12, width: 1, desc: "字长", enums: { 0: "8 数据位", 1: "9 数据位" } },
          { name: "OVER8", bit: 15, width: 1, desc: "过采样", enums: { 0: "x16", 1: "x8" } }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR3", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("BRR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("GTPR", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("ISR", "0x1C", 0x000000C0, 0x000000C0, "RO", [
          { name: "TXE", bit: 7, width: 1, desc: "发送数据寄存器空" },
          { name: "TC", bit: 6, width: 1, desc: "发送完成" },
          { name: "RXNE", bit: 5, width: 1, desc: "读数据寄存器非空" },
          { name: "ORE", bit: 3, width: 1, desc: "溢出错误" }
        ]),
        mkReg("ICR", "0x20", 0x00000000, 0x00000000, "WO"),
        mkReg("RDR", "0x24", 0x00000000, 0x00000000, "RO"),
        mkReg("TDR", "0x28", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "I2C1", base: "0x40005400", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "PE", bit: 0, width: 1, desc: "外设使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TXIE", bit: 1, width: 1, desc: "发送中断使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "RXIE", bit: 2, width: 1, desc: "接收中断使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "NACKIE", bit: 4, width: 1, desc: "NACK 中断使能", enums: { 0: "禁用", 1: "使能" } }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("OAR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("OAR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("TIMINGR", "0x10", 0x00303D5B, 0x00000000, "RW", [
          { name: "SCLL", bit: 0, width: 8, desc: "SCL 低电平周期" },
          { name: "SCLH", bit: 8, width: 8, desc: "SCL 高电平周期" },
          { name: "SDADEL", bit: 16, width: 4, desc: "数据保持时间" },
          { name: "SCLDEL", bit: 20, width: 4, desc: "数据建立时间" },
          { name: "PRESC", bit: 28, width: 4, desc: "时序预分频" }
        ]),
        mkReg("TIMEOUTR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("ISR", "0x18", 0x00000001, 0x00000001, "RO", [
          { name: "TXE", bit: 0, width: 1, desc: "发送数据寄存器空" },
          { name: "RXNE", bit: 2, width: 1, desc: "接收数据寄存器非空" },
          { name: "NACKF", bit: 4, width: 1, desc: "收到非应答" },
          { name: "TC", bit: 6, width: 1, desc: "传输完成" },
          { name: "BUSY", bit: 15, width: 1, desc: "总线忙" }
        ]),
        mkReg("ICR", "0x1C", 0x00000000, 0x00000000, "WO"),
        mkReg("PECR", "0x20", 0x00000000, 0x00000000, "RO"),
        mkReg("RXDR", "0x24", 0x00000000, 0x00000000, "RO"),
        mkReg("TXDR", "0x28", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "SPI1", base: "0x40013000", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "SPE", bit: 0, width: 1, desc: "SPI 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "MSTR", bit: 9, width: 1, desc: "主机选择", enums: { 0: "从机", 1: "主机" } },
          { name: "CPOL", bit: 1, width: 1, desc: "时钟极性", enums: { 0: "空闲低电平", 1: "空闲高电平" } },
          { name: "CPHA", bit: 2, width: 1, desc: "时钟相位", enums: { 0: "第一个边沿", 1: "第二个边沿" } }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CFG1", "0x08", 0x00000007, 0x00000007, "RW"),
        mkReg("CFG2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SR", "0x14", 0x00000002, 0x00000002, "RO", [
          { name: "RXP", bit: 0, width: 1, desc: "接收缓冲区非空" },
          { name: "TXP", bit: 1, width: 1, desc: "发送缓冲区空" },
          { name: "EOT", bit: 3, width: 1, desc: "传输结束" }
        ]),
        mkReg("DR", "0x18", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "ADC1", base: "0x40022000", clockState: "已使能", pinned: false, regs: [
        mkReg("ISR", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("IER", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "ADEN", bit: 0, width: 1, desc: "ADC 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "ADDIS", bit: 1, width: 1, desc: "ADC 关闭", enums: { 0: "禁用", 1: "禁用" } },
          { name: "ADSTART", bit: 2, width: 1, desc: "启动转换", enums: { 0: "未启动", 1: "启动" } },
          { name: "ADVREGEN", bit: 28, width: 1, desc: "稳压器使能", enums: { 0: "禁用", 1: "使能" } }
        ]),
        mkReg("CFGR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SMPR1", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("SMPR2", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("SQR1", "0x30", 0x00000000, 0x00000000, "RW"),
        mkReg("DR", "0x40", 0x00000000, 0x00000000, "RO")
      ]},
      { name: "EXTI", base: "0x58000000", clockState: "已使能", pinned: false, regs: [
        mkReg("RTSR1", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("FTSR1", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("SWIER1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("D3PMR1", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("CPUIMR1", "0x80", 0x00000000, 0x00000000, "RW"),
        mkReg("CPUEMR1", "0x84", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "SYSCFG", base: "0x58000400", clockState: "已使能", pinned: false, regs: [
        mkReg("PMCR", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR3", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR4", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "GPIOB", base: "0x58020400", clockState: "已使能", pinned: false, regs: [
        mkReg("MODER", "0x00", 0xABFFFFFF, 0xABFFFFFF, "RW"),
        mkReg("IDR", "0x10", 0x00000000, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000000, 0x00000000, "RW")
      ]}
    ]},
    // STM32F0 / G0 / L0：Cortex-M0+ 命名体系（GPIO MODER/OTYPER、USART ISR/RDR/TDR、I2C TIMINGR）
    stm32f0: { svd: "STM32F030.svd", peripherals: [
      { name: "TIM1", base: "0x40012C00", clockState: "已使能", pinned: true, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "CEN", bit: 0, width: 1, desc: "计数器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "UDIS", bit: 1, width: 1, desc: "更新禁用" },
          { name: "DIR", bit: 4, width: 1, desc: "方向", enums: { 0: "递增计数", 1: "递减计数" } },
          { name: "ARPE", bit: 7, width: 1, desc: "自动重载预装载", enums: { 0: "未缓冲", 1: "已缓冲" } }
        ]),
        mkReg("SR", "0x10", 0x00000000, 0x00000000, "RC_W0"),
        mkReg("CNT", "0x24", 0x00000000, 0x00000000, "RW"),
        mkReg("PSC", "0x28", 0x00000000, 0x00000000, "RW"),
        mkReg("ARR", "0x2C", 0x0000FFFF, 0x0000FFFF, "RW")
      ]},
      { name: "GPIOA", base: "0x48000000", clockState: "已使能", pinned: true, regs: [
        mkReg("MODER", "0x00", 0xEBFFEBFF, 0xEBFFEBFF, "RW", [
          { name: "MODER0", bit: 0, width: 2, desc: "端口 x0 模式", enums: { 0: "输入", 1: "输出", 2: "复用功能", 3: "模拟" } },
          { name: "MODER5", bit: 10, width: 2, desc: "端口 x5 模式", enums: { 0: "输入", 1: "输出", 2: "复用功能", 3: "模拟" } }
        ]),
        mkReg("OTYPER", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("OSPEEDR", "0x08", 0x0C000000, 0x0C000000, "RW"),
        mkReg("PUPDR", "0x0C", 0x24000000, 0x24000000, "RW"),
        mkReg("IDR", "0x10", 0x00000000, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("BSRR", "0x18", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "GPIOB", base: "0x48000400", clockState: "已使能", pinned: false, regs: [
        mkReg("MODER", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("IDR", "0x10", 0x00000000, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "RCC", base: "0x40021000", clockState: "已使能", pinned: true, regs: [
        mkReg("CR", "0x00", 0x00000003, 0x00000003, "RW", [
          { name: "HSION", bit: 0, width: 1, desc: "HSI16 使能" },
          { name: "HSEON", bit: 16, width: 1, desc: "HSE 使能" },
          { name: "PLLON", bit: 24, width: 1, desc: "PLL 使能" }
        ]),
        mkReg("CFGR", "0x04", 0x00000000, 0x00000000, "RW", [
          { name: "SW", bit: 0, width: 2, desc: "系统时钟切换", enums: { 0: "HSI16", 1: "HSE", 2: "PLL", 3: "HSI48" } },
          { name: "SWS", bit: 2, width: 2, desc: "系统时钟切换状态" }
        ]),
        mkReg("AHBENR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("APB2ENR", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("APB1ENR", "0x1C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA1", base: "0x40020000", clockState: "已使能", pinned: false, regs: [
        mkReg("ISR", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("IFCR", "0x04", 0x00000000, 0x00000000, "WO"),
        mkReg("CCR1", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "EN", bit: 0, width: 1, desc: "通道使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TCIE", bit: 1, width: 1, desc: "传输完成中断" },
          { name: "DIR", bit: 4, width: 1, desc: "数据传输方向", enums: { 0: "外设→存储器", 1: "存储器→外设" } },
          { name: "CIRC", bit: 5, width: 1, desc: "循环模式" }
        ]),
        mkReg("CNDTR1", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("CPAR1", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("CMAR1", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "USART1", base: "0x40013800", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "UE", bit: 0, width: 1, desc: "USART 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "RE", bit: 2, width: 1, desc: "接收器使能" },
          { name: "TE", bit: 3, width: 1, desc: "发送器使能" },
          { name: "M0", bit: 12, width: 1, desc: "字长", enums: { 0: "8 数据位", 1: "9 数据位" } }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR3", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("BRR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("ISR", "0x1C", 0x000000C0, 0x000000C0, "RO", [
          { name: "RXNE", bit: 5, width: 1, desc: "读数据寄存器非空" },
          { name: "TC", bit: 6, width: 1, desc: "发送完成" },
          { name: "TXE", bit: 7, width: 1, desc: "发送数据寄存器空" }
        ]),
        mkReg("ICR", "0x20", 0x00000000, 0x00000000, "WO"),
        mkReg("RDR", "0x24", 0x00000000, 0x00000000, "RO"),
        mkReg("TDR", "0x28", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "I2C1", base: "0x40005400", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "PE", bit: 0, width: 1, desc: "外设使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TXIE", bit: 1, width: 1, desc: "发送中断使能" },
          { name: "RXIE", bit: 2, width: 1, desc: "接收中断使能" }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("OAR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("OAR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("TIMINGR", "0x10", 0x00303D5B, 0x00000000, "RW", [
          { name: "SCLL", bit: 0, width: 8, desc: "SCL 低电平周期" },
          { name: "SCLH", bit: 8, width: 8, desc: "SCL 高电平周期" },
          { name: "PRESC", bit: 28, width: 4, desc: "时序预分频" }
        ]),
        mkReg("ISR", "0x18", 0x00000001, 0x00000001, "RO", [
          { name: "TXE", bit: 0, width: 1, desc: "发送数据寄存器空" },
          { name: "RXNE", bit: 2, width: 1, desc: "接收数据寄存器非空" },
          { name: "NACKF", bit: 4, width: 1, desc: "收到非应答" },
          { name: "BUSY", bit: 15, width: 1, desc: "总线忙" }
        ]),
        mkReg("ICR", "0x1C", 0x00000000, 0x00000000, "WO"),
        mkReg("RXDR", "0x24", 0x00000000, 0x00000000, "RO"),
        mkReg("TXDR", "0x28", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "SPI1", base: "0x40013000", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "CPHA", bit: 0, width: 1, desc: "时钟相位" },
          { name: "CPOL", bit: 1, width: 1, desc: "时钟极性" },
          { name: "MSTR", bit: 2, width: 1, desc: "主机选择", enums: { 0: "从机", 1: "主机" } },
          { name: "SPE", bit: 6, width: 1, desc: "SPI 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "BR", bit: 3, width: 3, desc: "波特率控制" }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("SR", "0x08", 0x00000002, 0x00000002, "RO"),
        mkReg("DR", "0x0C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "ADC1", base: "0x40012400", clockState: "已使能", pinned: false, regs: [
        mkReg("ISR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("IER", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "ADEN", bit: 0, width: 1, desc: "ADC 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "ADSTART", bit: 2, width: 1, desc: "启动转换" },
          { name: "ADVREGEN", bit: 28, width: 1, desc: "稳压器使能" }
        ]),
        mkReg("CFGR1", "0x0C", 0x00000000, 0x00000000, "RW", [
          { name: "CONT", bit: 13, width: 1, desc: "连续转换" },
          { name: "EXTEN", bit: 10, width: 2, desc: "外部触发使能" }
        ]),
        mkReg("SMPR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("CHSELR", "0x28", 0x00000000, 0x00000000, "RW"),
        mkReg("DR", "0x40", 0x00000000, 0x00000000, "RO")
      ]},
      { name: "EXTI", base: "0x40010400", clockState: "已使能", pinned: false, regs: [
        mkReg("IMR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("EMR", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("RTSR", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("FTSR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SWIER", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("PR", "0x14", 0x00000000, 0x00000000, "RC_W1")
      ]},
      { name: "SYSCFG", base: "0x40010000", clockState: "已使能", pinned: false, regs: [
        mkReg("CFGR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "MEM_MODE", bit: 0, width: 2, desc: "存储器映射选择" },
          { name: "PA11_RMP", bit: 3, width: 1, desc: "PA11 引脚重映射" }
        ]),
        mkReg("EXTICR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR3", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR4", "0x14", 0x00000000, 0x00000000, "RW")
      ]}
    ]},
    // STM32G4：Cortex-M4F + DMAMUX / CSELR（SPI 为新版 CFG1/CFG2 结构）
    stm32g4: { svd: "STM32G431.svd", peripherals: [
      { name: "TIM1", base: "0x40012C00", clockState: "已使能", pinned: true, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "CEN", bit: 0, width: 1, desc: "计数器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "DIR", bit: 4, width: 1, desc: "方向", enums: { 0: "递增计数", 1: "递减计数" } },
          { name: "CMS", bit: 5, width: 2, desc: "中央对齐模式选择" },
          { name: "ARPE", bit: 7, width: 1, desc: "自动重载预装载" }
        ]),
        mkReg("SR", "0x10", 0x00000000, 0x00000000, "RC_W0"),
        mkReg("CNT", "0x24", 0x00000000, 0x00000000, "RW"),
        mkReg("PSC", "0x28", 0x00000000, 0x00000000, "RW"),
        mkReg("ARR", "0x2C", 0x0000FFFF, 0x0000FFFF, "RW"),
        mkReg("CCR1", "0x34", 0x00000000, 0x00000000, "RW"),
        mkReg("BDTR", "0x44", 0x00000000, 0x00000000, "RW", [
          { name: "MOE", bit: 15, width: 1, desc: "主输出使能" },
          { name: "AOE", bit: 14, width: 1, desc: "自动输出使能" }
        ])
      ]},
      { name: "GPIOA", base: "0x48000000", clockState: "已使能", pinned: true, regs: [
        mkReg("MODER", "0x00", 0xEBFFEBFF, 0xEBFFEBFF, "RW", [
          { name: "MODER0", bit: 0, width: 2, desc: "端口 x0 模式", enums: { 0: "输入", 1: "输出", 2: "复用功能", 3: "模拟" } },
          { name: "MODER5", bit: 10, width: 2, desc: "端口 x5 模式", enums: { 0: "输入", 1: "输出", 2: "复用功能", 3: "模拟" } }
        ]),
        mkReg("OTYPER", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("IDR", "0x10", 0x00000000, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("BSRR", "0x18", 0x00000000, 0x00000000, "WO"),
        mkReg("AFRL", "0x20", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "GPIOB", base: "0x48000400", clockState: "已使能", pinned: false, regs: [
        mkReg("MODER", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("IDR", "0x10", 0x00000000, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "RCC", base: "0x40021000", clockState: "已使能", pinned: true, regs: [
        mkReg("CR", "0x00", 0x00000063, 0x00000063, "RW", [
          { name: "HSION", bit: 8, width: 1, desc: "HSI16 使能" },
          { name: "HSEON", bit: 16, width: 1, desc: "HSE 使能" },
          { name: "PLLON", bit: 24, width: 1, desc: "PLL 使能" }
        ]),
        mkReg("PLLCFGR", "0x0C", 0x00001000, 0x00001000, "RW", [
          { name: "PLLSRC", bit: 0, width: 2, desc: "PLL 输入时钟源" },
          { name: "PLLM", bit: 4, width: 4, desc: "PLL 输入分频" },
          { name: "PLLN", bit: 8, width: 7, desc: "PLL 倍频系数" }
        ]),
        mkReg("AHB1ENR", "0x48", 0x00000000, 0x00000000, "RW"),
        mkReg("APB1ENR1", "0x58", 0x00000000, 0x00000000, "RW"),
        mkReg("APB2ENR", "0x60", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA1", base: "0x40020000", clockState: "已使能", pinned: false, regs: [
        mkReg("ISR", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("IFCR", "0x04", 0x00000000, 0x00000000, "WO"),
        mkReg("CCR1", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "EN", bit: 0, width: 1, desc: "通道使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TCIE", bit: 1, width: 1, desc: "传输完成中断" },
          { name: "DIR", bit: 4, width: 1, desc: "数据传输方向", enums: { 0: "外设→存储器", 1: "存储器→外设" } },
          { name: "CIRC", bit: 5, width: 1, desc: "循环模式" }
        ]),
        mkReg("CNDTR1", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("CPAR1", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("CMAR1", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("CSELR", "0xA8", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMAMUX1", base: "0x40020800", clockState: "已使能", pinned: false, regs: [
        mkReg("CCR0", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "DMAREQ_ID", bit: 0, width: 7, desc: "DMA 请求源" },
          { name: "SOE", bit: 8, width: 1, desc: "同步覆盖" },
          { name: "GE", bit: 16, width: 1, desc: "发生器使能" }
        ]),
        mkReg("CCR1", "0x04", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "USART1", base: "0x40013800", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "UE", bit: 0, width: 1, desc: "USART 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "RE", bit: 2, width: 1, desc: "接收器使能" },
          { name: "TE", bit: 3, width: 1, desc: "发送器使能" }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR3", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("BRR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("ISR", "0x1C", 0x000000C0, 0x000000C0, "RO", [
          { name: "RXNE", bit: 5, width: 1, desc: "读数据寄存器非空" },
          { name: "TC", bit: 6, width: 1, desc: "发送完成" },
          { name: "TXE", bit: 7, width: 1, desc: "发送数据寄存器空" }
        ]),
        mkReg("ICR", "0x20", 0x00000000, 0x00000000, "WO"),
        mkReg("RDR", "0x24", 0x00000000, 0x00000000, "RO"),
        mkReg("TDR", "0x28", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "I2C1", base: "0x40005400", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "PE", bit: 0, width: 1, desc: "外设使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TXIE", bit: 1, width: 1, desc: "发送中断使能" },
          { name: "RXIE", bit: 2, width: 1, desc: "接收中断使能" }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("TIMINGR", "0x10", 0x00303D5B, 0x00000000, "RW", [
          { name: "SCLL", bit: 0, width: 8, desc: "SCL 低电平周期" },
          { name: "SCLH", bit: 8, width: 8, desc: "SCL 高电平周期" },
          { name: "PRESC", bit: 28, width: 4, desc: "时序预分频" }
        ]),
        mkReg("ISR", "0x18", 0x00000001, 0x00000001, "RO"),
        mkReg("ICR", "0x1C", 0x00000000, 0x00000000, "WO"),
        mkReg("RXDR", "0x24", 0x00000000, 0x00000000, "RO"),
        mkReg("TXDR", "0x28", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "SPI1", base: "0x40013000", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "SPE", bit: 0, width: 1, desc: "SPI 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "MSTR", bit: 9, width: 1, desc: "主机选择", enums: { 0: "从机", 1: "主机" } },
          { name: "CPOL", bit: 1, width: 1, desc: "时钟极性" },
          { name: "CPHA", bit: 2, width: 1, desc: "时钟相位" }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CFG1", "0x08", 0x00000007, 0x00000007, "RW"),
        mkReg("CFG2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SR", "0x14", 0x00000002, 0x00000002, "RO"),
        mkReg("DR", "0x18", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "ADC1", base: "0x50000000", clockState: "已使能", pinned: false, regs: [
        mkReg("ISR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("IER", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "ADEN", bit: 0, width: 1, desc: "ADC 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "ADSTART", bit: 2, width: 1, desc: "启动转换" },
          { name: "ADVREGEN", bit: 28, width: 1, desc: "稳压器使能" }
        ]),
        mkReg("CFGR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SMPR1", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("SMPR2", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("SQR1", "0x30", 0x00000000, 0x00000000, "RW"),
        mkReg("DR", "0x40", 0x00000000, 0x00000000, "RO")
      ]},
      { name: "EXTI", base: "0x40010400", clockState: "已使能", pinned: false, regs: [
        mkReg("IMR1", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("EMR1", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("RTSR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("FTSR1", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SWIER1", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("PR1", "0x14", 0x00000000, 0x00000000, "RC_W1"),
        mkReg("EXTICR1", "0x60", 0x00000000, 0x00000000, "RW")
      ]}
    ]},
    stm32h5: { svd: "STM32H563.svd", peripherals: [
      { name: "TIM1", base: "0x40012C00", clockState: "已使能", pinned: true, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "CEN", bit: 0, width: 1, desc: "计数器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "DIR", bit: 4, width: 1, desc: "方向", enums: { 0: "递增计数", 1: "递减计数" } }
        ]),
        mkReg("SR", "0x10", 0x00000000, 0x00000000, "RC_W0"),
        mkReg("CNT", "0x24", 0x00000000, 0x00000000, "RW"),
        mkReg("ARR", "0x2C", 0x0000FFFF, 0x0000FFFF, "RW")
      ]},
      { name: "GPIOA", base: "0x42020000", clockState: "已使能", pinned: true, regs: [
        mkReg("MODER", "0x00", 0xEBFFEBFF, 0xEBFFEBFF, "RW", [
          { name: "MODER0", bit: 0, width: 2, desc: "端口 x0 模式", enums: { 0: "输入", 1: "输出", 2: "复用功能", 3: "模拟" } }
        ]),
        mkReg("IDR", "0x10", 0x00000000, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "GPIOB", base: "0x42020400", clockState: "已使能", pinned: false, regs: [
        mkReg("MODER", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("IDR", "0x10", 0x00000000, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "RCC", base: "0x44020C00", clockState: "已使能", pinned: true, regs: [
        mkReg("CR", "0x00", 0x00000015, 0x00000015, "RW", [
          { name: "HSION", bit: 0, width: 1, desc: "HSI 使能" },
          { name: "HSEON", bit: 16, width: 1, desc: "HSE 使能" },
          { name: "PLL1ON", bit: 24, width: 1, desc: "PLL1 使能" }
        ]),
        mkReg("CFGR1", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("AHB2ENR", "0x9C", 0x00000000, 0x00000000, "RW"),
        mkReg("APB1ENR1", "0xAC", 0x00000000, 0x00000000, "RW"),
        mkReg("APB2ENR", "0xB4", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "GPDMA1", base: "0x40020050", clockState: "已使能", pinned: false, regs: [
        mkReg("C0CR", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "EN", bit: 0, width: 1, desc: "通道使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "SUSP", bit: 2, width: 1, desc: "通道挂起" },
          { name: "RESET", bit: 3, width: 1, desc: "通道复位" },
          { name: "DIR", bit: 6, width: 2, desc: "传输方向" }
        ]),
        mkReg("C0TR1", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("C0TR2", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("C0BR1", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("C0SAR", "0x1C", 0x00000000, 0x00000000, "RW"),
        mkReg("C0DAR", "0x20", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "USART1", base: "0x40013800", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "UE", bit: 0, width: 1, desc: "USART 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "RE", bit: 2, width: 1, desc: "接收器使能" },
          { name: "TE", bit: 3, width: 1, desc: "发送器使能" }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR3", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("BRR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("ISR", "0x1C", 0x000000C0, 0x000000C0, "RO"),
        mkReg("RDR", "0x24", 0x00000000, 0x00000000, "RO"),
        mkReg("TDR", "0x28", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "I2C1", base: "0x40005400", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("TIMINGR", "0x10", 0x00303D5B, 0x00000000, "RW"),
        mkReg("ISR", "0x18", 0x00000001, 0x00000001, "RO"),
        mkReg("ICR", "0x1C", 0x00000000, 0x00000000, "WO"),
        mkReg("RXDR", "0x24", 0x00000000, 0x00000000, "RO"),
        mkReg("TXDR", "0x28", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "SPI1", base: "0x40013000", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CFG1", "0x08", 0x00000007, 0x00000007, "RW"),
        mkReg("CFG2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SR", "0x14", 0x00000002, 0x00000002, "RO"),
        mkReg("DR", "0x18", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "ADC1", base: "0x42028000", clockState: "已使能", pinned: false, regs: [
        mkReg("ISR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("IER", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "ADEN", bit: 0, width: 1, desc: "ADC 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "ADSTART", bit: 2, width: 1, desc: "启动转换" }
        ]),
        mkReg("CFGR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SMPR1", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("SQR1", "0x30", 0x00000000, 0x00000000, "RW"),
        mkReg("DR", "0x40", 0x00000000, 0x00000000, "RO")
      ]},
      { name: "EXTI", base: "0x44022000", clockState: "已使能", pinned: false, regs: [
        mkReg("RTSR1", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("FTSR1", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("SWIER1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("CPUIMR1", "0x80", 0x00000000, 0x00000000, "RW"),
        mkReg("CPUEMR1", "0x84", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "SYSCFG", base: "0x44004000", clockState: "已使能", pinned: false, regs: [
        mkReg("PMCR", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR3", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR4", "0x14", 0x00000000, 0x00000000, "RW")
      ]}
    ]},
    stm32f4: { svd: "STM32F407.svd", peripherals: [
      { name: "TIM1", base: "0x40010000", clockState: "已使能", pinned: true, regs: [
        mkReg("CR1", "0x00", 0x00000081, 0x00000000, "RW", [
          { name: "CEN", bit: 0, width: 1, desc: "计数器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "UDIS", bit: 1, width: 1, desc: "更新禁用", enums: { 0: "UEV 使能", 1: "UEV 禁用" } },
          { name: "DIR", bit: 4, width: 1, desc: "方向", enums: { 0: "递增计数", 1: "递减计数" } },
          { name: "ARPE", bit: 7, width: 1, desc: "自动重载预装载", enums: { 0: "未缓冲", 1: "已缓冲" } }
        ]),
        mkReg("SR", "0x10", 0x00000000, 0x00000000, "RC_W0"),
        mkReg("CNT", "0x24", 0x00002200, 0x00000000, "RW"),
        mkReg("ARR", "0x2C", 0x00004800, 0x0000FFFF, "RW")
      ]},
      { name: "GPIOA", base: "0x40020000", clockState: "已使能", pinned: true, regs: [
        mkReg("MODER", "0x00", 0xA8000000, 0xA8000000, "RW", [
          { name: "MODER0", bit: 0, width: 2, desc: "端口 x0 模式", enums: { 0: "输入", 1: "输出", 2: "复用功能", 3: "模拟" } },
          { name: "MODER5", bit: 10, width: 2, desc: "端口 x5 模式", enums: { 0: "输入", 1: "输出", 2: "复用功能", 3: "模拟" } },
          { name: "MODER13", bit: 26, width: 2, desc: "端口 x13 模式", enums: { 0: "输入", 1: "输出", 2: "复用功能", 3: "模拟" } }
        ]),
        mkReg("IDR", "0x10", 0x0000A512, 0x00000000, "RO"),
        mkReg("ODR", "0x14", 0x00000020, 0x00000000, "RW")
      ]},
      { name: "RCC", base: "0x40023800", clockState: "已使能", pinned: true, regs: [
        mkReg("CR", "0x00", 0x03035083, 0x00000083, "RW"),
        mkReg("PLLCFGR", "0x04", 0x24003010, 0x24003010, "RW"),
        mkReg("APB2ENR", "0x44", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA1", base: "0x40026000", clockState: "已使能", pinned: false, regs: [
        mkReg("LISR", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("HISR", "0x04", 0x00000000, 0x00000000, "RO"),
        mkReg("S0CR", "0x10", 0x00000000, 0x00000000, "RW", [
          { name: "EN", bit: 0, width: 1, desc: "数据流使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "CHSEL", bit: 25, width: 3, desc: "通道选择" },
          { name: "DIR", bit: 6, width: 2, desc: "数据传输方向", enums: { 0: "外设→存储器", 1: "存储器→外设", 2: "存储器→存储器" } },
          { name: "CIRC", bit: 8, width: 1, desc: "循环模式", enums: { 0: "正常", 1: "循环" } },
          { name: "PSIZE", bit: 11, width: 2, desc: "外设数据宽度", enums: { 0: "字节", 1: "半字", 2: "字" } },
          { name: "MSIZE", bit: 13, width: 2, desc: "存储器数据宽度", enums: { 0: "字节", 1: "半字", 2: "字" } }
        ]),
        mkReg("S0NDTR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("S0PAR", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("S0M0AR", "0x1C", 0x00000000, 0x00000000, "RW"),
        mkReg("S0M1AR", "0x20", 0x00000000, 0x00000000, "RW"),
        mkReg("S1CR", "0x28", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA2", base: "0x40026400", clockState: "已使能", pinned: false, regs: [
        mkReg("LISR", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("HISR", "0x04", 0x00000000, 0x00000000, "RO"),
        mkReg("S0CR", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("S0NDTR", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("S0PAR", "0x18", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "USART1", base: "0x40011000", clockState: "已使能", pinned: false, regs: [
        mkReg("SR", "0x00", 0x000000C0, 0x000000C0, "RO", [
          { name: "RXNE", bit: 5, width: 1, desc: "读数据寄存器非空" },
          { name: "TC", bit: 6, width: 1, desc: "发送完成" },
          { name: "TXE", bit: 7, width: 1, desc: "发送数据寄存器空" },
          { name: "ORE", bit: 3, width: 1, desc: "溢出错误" }
        ]),
        mkReg("DR", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("BRR", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("CR1", "0x0C", 0x00000000, 0x00000000, "RW", [
          { name: "UE", bit: 13, width: 1, desc: "USART 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "RE", bit: 2, width: 1, desc: "接收器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TE", bit: 3, width: 1, desc: "发送器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "M", bit: 12, width: 1, desc: "字长", enums: { 0: "8 数据位", 1: "9 数据位" } }
        ])
      ]},
      { name: "I2C1", base: "0x40005400", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "PE", bit: 0, width: 1, desc: "外设使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "START", bit: 8, width: 1, desc: "启动生成" },
          { name: "STOP", bit: 9, width: 1, desc: "停止生成" },
          { name: "ACK", bit: 10, width: 1, desc: "应答使能", enums: { 0: "NACK", 1: "ACK" } },
          { name: "SWRST", bit: 15, width: 1, desc: "软件复位" }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("OAR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("OAR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("DR", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("SR1", "0x14", 0x00000000, 0x00000000, "RO"),
        mkReg("SR2", "0x18", 0x00000000, 0x00000000, "RO"),
        mkReg("CCR", "0x1C", 0x00000000, 0x00000000, "RW"),
        mkReg("TRISE", "0x20", 0x00000002, 0x00000002, "RW")
      ]},
      { name: "SPI1", base: "0x40013000", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "CPHA", bit: 0, width: 1, desc: "时钟相位", enums: { 0: "第一个边沿", 1: "第二个边沿" } },
          { name: "CPOL", bit: 1, width: 1, desc: "时钟极性", enums: { 0: "空闲低电平", 1: "空闲高电平" } },
          { name: "MSTR", bit: 2, width: 1, desc: "主机选择", enums: { 0: "从机", 1: "主机" } },
          { name: "SPE", bit: 6, width: 1, desc: "SPI 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "BR", bit: 3, width: 3, desc: "波特率控制" }
        ]),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("SR", "0x08", 0x00000002, 0x00000002, "RO"),
        mkReg("DR", "0x0C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "ADC1", base: "0x40012000", clockState: "已使能", pinned: false, regs: [
        mkReg("SR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("CR1", "0x04", 0x00000000, 0x00000000, "RW", [
          { name: "SCAN", bit: 8, width: 1, desc: "扫描模式", enums: { 0: "禁用", 1: "使能" } },
          { name: "EOCIE", bit: 5, width: 1, desc: "转换结束中断使能" },
          { name: "RES", bit: 24, width: 2, desc: "分辨率", enums: { 0: "12 位", 1: "10 位", 2: "8 位", 3: "6 位" } }
        ]),
        mkReg("CR2", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("SMPR1", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SMPR2", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("SQR1", "0x2C", 0x00000000, 0x00000000, "RW"),
        mkReg("DR", "0x4C", 0x00000000, 0x00000000, "RO")
      ]},
      { name: "EXTI", base: "0x40013C00", clockState: "已使能", pinned: false, regs: [
        mkReg("IMR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("EMR", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("RTSR", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("FTSR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SWIER", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("PR", "0x14", 0x00000000, 0x00000000, "RC_W1")
      ]},
      { name: "SYSCFG", base: "0x40013800", clockState: "已使能", pinned: false, regs: [
        mkReg("MEMRMP", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("PMC", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR3", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR4", "0x14", 0x00000000, 0x00000000, "RW")
      ]}
    ]},
    stm32f1: { svd: "STM32F103.svd", peripherals: [
      { name: "TIM1", base: "0x40012C00", clockState: "已使能", pinned: true, regs: [
        mkReg("CR1", "0x00", 0x00000001, 0x00000000, "RW", [
          { name: "CEN", bit: 0, width: 1, desc: "计数器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "UDIS", bit: 1, width: 1, desc: "更新禁用", enums: { 0: "UEV 使能", 1: "UEV 禁用" } },
          { name: "DIR", bit: 4, width: 1, desc: "方向", enums: { 0: "递增计数", 1: "递减计数" } },
          { name: "ARPE", bit: 7, width: 1, desc: "自动重载预装载", enums: { 0: "未缓冲", 1: "已缓冲" } }
        ]),
        mkReg("SR", "0x10", 0x00000000, 0x00000000, "RC_W0"),
        mkReg("CNT", "0x24", 0x00000412, 0x00000000, "RW"),
        mkReg("ARR", "0x2C", 0x00004800, 0x0000FFFF, "RW"),
        mkReg("PSC", "0x28", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "GPIOA", base: "0x40010800", clockState: "已使能", pinned: true, regs: [
        mkReg("CRL", "0x00", 0x44444444, 0x44444444, "RW", [
          { name: "MODE0", bit: 0, width: 2, desc: "端口 0 模式", enums: { 0: "输入", 1: "10 MHz", 2: "2 MHz", 3: "50 MHz" } },
          { name: "CNF0", bit: 2, width: 2, desc: "端口 0 配置", enums: { 0: "模拟/浮空输入", 1: "上拉/下拉输入", 2: "推挽输出", 3: "开漏输出" } },
          { name: "MODE7", bit: 28, width: 2, desc: "端口 7 模式" }
        ]),
        mkReg("CRH", "0x04", 0x44444444, 0x44444444, "RW"),
        mkReg("IDR", "0x08", 0x00000000, 0x00000000, "RO"),
        mkReg("ODR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("BSRR", "0x10", 0x00000000, 0x00000000, "WO"),
        mkReg("BRR", "0x14", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "RCC", base: "0x40021000", clockState: "已使能", pinned: true, regs: [
        mkReg("CR", "0x00", 0x03035083, 0x00000083, "RW", [
          { name: "HSION", bit: 0, width: 1, desc: "内部 8 MHz RC 使能" },
          { name: "HSEON", bit: 16, width: 1, desc: "外部 HSE 使能" },
          { name: "PLLON", bit: 24, width: 1, desc: "PLL 使能" },
          { name: "CSSON", bit: 19, width: 1, desc: "时钟安全系统" }
        ]),
        mkReg("CFGR", "0x04", 0x001D0402, 0x00000000, "RW"),
        mkReg("APB2ENR", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("APB1ENR", "0x1C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA1", base: "0x40020000", clockState: "已使能", pinned: false, regs: [
        mkReg("ISR", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("IFCR", "0x04", 0x00000000, 0x00000000, "WO"),
        mkReg("CCR1", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "EN", bit: 0, width: 1, desc: "通道使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TCIE", bit: 1, width: 1, desc: "传输完成中断" },
          { name: "DIR", bit: 4, width: 1, desc: "数据传输方向", enums: { 0: "外设→存储器", 1: "存储器→外设" } },
          { name: "CIRC", bit: 5, width: 1, desc: "循环模式", enums: { 0: "正常", 1: "循环" } }
        ]),
        mkReg("CNDTR1", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("CPAR1", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("CMAR1", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("CCR2", "0x1C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "USART1", base: "0x40013800", clockState: "已使能", pinned: false, regs: [
        mkReg("SR", "0x00", 0x000000C0, 0x000000C0, "RO", [
          { name: "RXNE", bit: 5, width: 1, desc: "读数据寄存器非空" },
          { name: "TC", bit: 6, width: 1, desc: "发送完成" },
          { name: "TXE", bit: 7, width: 1, desc: "发送数据寄存器空" }
        ]),
        mkReg("DR", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("BRR", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("CR1", "0x0C", 0x00000000, 0x00000000, "RW", [
          { name: "UE", bit: 13, width: 1, desc: "USART 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "RE", bit: 2, width: 1, desc: "接收器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TE", bit: 3, width: 1, desc: "发送器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "M", bit: 12, width: 1, desc: "字长", enums: { 0: "8 数据位", 1: "9 数据位" } }
        ]),
        mkReg("CR2", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("CR3", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "I2C1", base: "0x40005400", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("OAR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("OAR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("DR", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("SR1", "0x14", 0x00000000, 0x00000000, "RO"),
        mkReg("SR2", "0x18", 0x00000000, 0x00000000, "RO"),
        mkReg("CCR", "0x1C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "SPI1", base: "0x40013000", clockState: "已使能", pinned: false, regs: [
        mkReg("CR1", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("CR2", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("SR", "0x08", 0x00000002, 0x00000002, "RO"),
        mkReg("DR", "0x0C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "ADC1", base: "0x40012400", clockState: "已使能", pinned: false, regs: [
        mkReg("SR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("CR1", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CR2", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "ADON", bit: 0, width: 1, desc: "ADC 转换器开启", enums: { 0: "关", 1: "开" } },
          { name: "CONT", bit: 1, width: 1, desc: "连续转换" },
          { name: "EXTTRIG", bit: 20, width: 1, desc: "外部触发使能" },
          { name: "SWSTART", bit: 22, width: 1, desc: "软件触发启动转换" }
        ]),
        mkReg("SMPR1", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SMPR2", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("DR", "0x4C", 0x00000000, 0x00000000, "RO")
      ]},
      { name: "AFIO", base: "0x40010000", clockState: "已使能", pinned: false, regs: [
        mkReg("EVCR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("MAPR", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR1", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR2", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR3", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("EXTICR4", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "EXTI", base: "0x40010400", clockState: "已使能", pinned: false, regs: [
        mkReg("IMR", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("EMR", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("RTSR", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("FTSR", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SWIER", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("PR", "0x14", 0x00000000, 0x00000000, "RC_W1")
      ]}
    ]},
    gd32: { svd: "GD32F470.svd", peripherals: [
      { name: "TIMER0", base: "0x40010000", clockState: "已使能", pinned: true, regs: [
        mkReg("CTL0", "0x00", 0x00000081, 0x00000000, "RW", [
          { name: "CEN", bit: 0, width: 1, desc: "计数器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "UPDIS", bit: 1, width: 1, desc: "更新禁用", enums: { 0: "更新使能", 1: "更新禁用" } },
          { name: "DIR", bit: 4, width: 1, desc: "计数方向", enums: { 0: "递增计数", 1: "递减计数" } },
          { name: "ARSE", bit: 7, width: 1, desc: "自动重载影子寄存器使能", enums: { 0: "影子寄存器关闭", 1: "影子寄存器开启" } },
          { name: "CAM", bit: 5, width: 2, desc: "计数器对齐模式", enums: { 0: "边沿对齐", 1: "中央对齐 1", 2: "中央对齐 2", 3: "中央对齐 3" } }
        ]),
        mkReg("CTL1", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("SWEVG", "0x14", 0x00000000, 0x00000000, "WO"),
        mkReg("CHCTL0", "0x18", 0x00000068, 0x00000000, "RW"),
        mkReg("CHCTL2", "0x20", 0x00000000, 0x00000000, "RW"),
        mkReg("CNT", "0x24", 0x00001200, 0x00000000, "RW"),
        mkReg("PSC", "0x28", 0x00000000, 0x00000000, "RW"),
        mkReg("CAR", "0x2C", 0x00004800, 0x0000FFFF, "RW"),
        mkReg("CH0CV", "0x34", 0x00001200, 0x00000000, "RW")
      ]},
      { name: "GPIOA", base: "0x40020000", clockState: "已使能", pinned: true, regs: [
        mkReg("CTL", "0x00", 0xA8000000, 0x00000000, "RW", [
          { name: "CTL0", bit: 0, width: 2, desc: "端口 0 模式", enums: { 0: "输入", 1: "推挽输出", 2: "复用功能", 3: "模拟" } },
          { name: "OMODE0", bit: 2, width: 2, desc: "端口 0 输出速度", enums: { 0: "2 MHz", 1: "25 MHz", 2: "50 MHz", 3: "200 MHz" } },
          { name: "CTL13", bit: 26, width: 2, desc: "端口 13 模式" }
        ]),
        mkReg("ISTAT", "0x04", 0x0000A512, 0x00000000, "RO"),
        mkReg("OCTL", "0x08", 0x00000020, 0x00000000, "RW"),
        mkReg("BOP", "0x0C", 0x00000000, 0x00000000, "WO"),
        mkReg("BC", "0x10", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "GPIOB", base: "0x40020400", clockState: "已使能", pinned: false, regs: [
        mkReg("CTL", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("ISTAT", "0x04", 0x00000000, 0x00000000, "RO"),
        mkReg("OCTL", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("BOP", "0x0C", 0x00000000, 0x00000000, "WO")
      ]},
      { name: "RCU", base: "0x40023800", clockState: "已使能", pinned: true, regs: [
        mkReg("CTL", "0x00", 0x03035083, 0x00000083, "RW", [
          { name: "IRC16MEN", bit: 0, width: 1, desc: "内部 16 MHz RC 使能" },
          { name: "HXTALEN", bit: 16, width: 1, desc: "高速晶振使能" },
          { name: "PLLEN", bit: 24, width: 1, desc: "PLL 使能" },
          { name: "CKM", bit: 19, width: 1, desc: "时钟安全系统" }
        ]),
        mkReg("CFG0", "0x04", 0x001D0402, 0x00000000, "RW"),
        mkReg("INT", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("AHB1EN", "0x30", 0x00000000, 0x00000000, "RW"),
        mkReg("APB2EN", "0x34", 0x00000000, 0x00000000, "RW"),
        mkReg("APB1EN", "0x40", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA0", base: "0x40026000", clockState: "已使能", pinned: false, regs: [
        mkReg("INTF0", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("INTF1", "0x04", 0x00000000, 0x00000000, "RO"),
        mkReg("CH0CTL", "0x10", 0x00000000, 0x00000000, "RW", [
          { name: "CHEN", bit: 0, width: 1, desc: "通道使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TCIE", bit: 1, width: 1, desc: "传输完成中断" },
          { name: "DIR", bit: 4, width: 1, desc: "数据传输方向", enums: { 0: "外设→存储器", 1: "存储器→外设" } },
          { name: "CIRC", bit: 5, width: 1, desc: "循环模式", enums: { 0: "正常", 1: "循环" } },
          { name: "PWIDTH", bit: 8, width: 2, desc: "外设传输宽度", enums: { 0: "8 位", 1: "16 位", 2: "32 位" } },
          { name: "MWIDTH", bit: 10, width: 2, desc: "存储器传输宽度", enums: { 0: "8 位", 1: "16 位", 2: "32 位" } }
        ]),
        mkReg("CH0CNT", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("CH0PADDR", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("CH0MADDR", "0x1C", 0x00000000, 0x00000000, "RW"),
        mkReg("CH1CTL", "0x20", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "DMA1", base: "0x40026400", clockState: "已使能", pinned: false, regs: [
        mkReg("INTF0", "0x00", 0x00000000, 0x00000000, "RO"),
        mkReg("INTF1", "0x04", 0x00000000, 0x00000000, "RO"),
        mkReg("CH0CTL", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("CH0CNT", "0x14", 0x00000000, 0x00000000, "RW"),
        mkReg("CH0PADDR", "0x18", 0x00000000, 0x00000000, "RW"),
        mkReg("CH0MADDR", "0x1C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "USART0", base: "0x40011000", clockState: "已使能", pinned: false, regs: [
        mkReg("STAT", "0x00", 0x000000C0, 0x000000C0, "RO", [
          { name: "RBNE", bit: 5, width: 1, desc: "读数据缓冲区非空" },
          { name: "TC", bit: 6, width: 1, desc: "发送完成" },
          { name: "TBE", bit: 7, width: 1, desc: "发送数据缓冲区空" },
          { name: "ORERR", bit: 3, width: 1, desc: "溢出错误" }
        ]),
        mkReg("DATA", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("BAUD", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("CTL0", "0x0C", 0x00000000, 0x00000000, "RW", [
          { name: "REN", bit: 2, width: 1, desc: "接收器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "TEN", bit: 3, width: 1, desc: "发送器使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "UEN", bit: 13, width: 1, desc: "USART 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "WL", bit: 12, width: 1, desc: "字长", enums: { 0: "8 数据位", 1: "9 数据位" } }
        ]),
        mkReg("CTL1", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("CTL2", "0x14", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "USART1", base: "0x40004400", clockState: "已使能", pinned: false, regs: [
        mkReg("STAT", "0x00", 0x000000C0, 0x000000C0, "RO"),
        mkReg("DATA", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("BAUD", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("CTL0", "0x0C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "I2C0", base: "0x40005400", clockState: "已使能", pinned: false, regs: [
        mkReg("CTL0", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "I2CEN", bit: 0, width: 1, desc: "I2C 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "START", bit: 8, width: 1, desc: "启动生成" },
          { name: "STOP", bit: 9, width: 1, desc: "停止生成" },
          { name: "ACKEN", bit: 10, width: 1, desc: "应答使能" }
        ]),
        mkReg("CTL1", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("SADDR0", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("DATA", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("STAT0", "0x14", 0x00000000, 0x00000000, "RO"),
        mkReg("STAT1", "0x18", 0x00000000, 0x00000000, "RO"),
        mkReg("CKCFG", "0x1C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "SPI0", base: "0x40013000", clockState: "已使能", pinned: false, regs: [
        mkReg("CTL0", "0x00", 0x00000000, 0x00000000, "RW", [
          { name: "SPIEN", bit: 6, width: 1, desc: "SPI 使能", enums: { 0: "禁用", 1: "使能" } },
          { name: "MSTMOD", bit: 2, width: 1, desc: "主机模式", enums: { 0: "从机", 1: "主机" } },
          { name: "CKPL", bit: 1, width: 1, desc: "时钟极性", enums: { 0: "空闲低电平", 1: "空闲高电平" } },
          { name: "CKPH", bit: 0, width: 1, desc: "时钟相位", enums: { 0: "第一个边沿", 1: "第二个边沿" } }
        ]),
        mkReg("CTL1", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("STAT", "0x08", 0x00000002, 0x00000002, "RO"),
        mkReg("DATA", "0x0C", 0x00000000, 0x00000000, "RW")
      ]},
      { name: "ADC0", base: "0x40012000", clockState: "已使能", pinned: false, regs: [
        mkReg("STAT", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("CTL0", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("CTL1", "0x08", 0x00000000, 0x00000000, "RW", [
          { name: "ADCON", bit: 0, width: 1, desc: "ADC 开启", enums: { 0: "关", 1: "开" } },
          { name: "CONT", bit: 1, width: 1, desc: "连续转换" },
          { name: "ETSRC", bit: 20, width: 1, desc: "外部触发使能" },
          { name: "SWRCST", bit: 22, width: 1, desc: "软件触发" }
        ]),
        mkReg("SAMPT0", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SAMPT1", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("RSQ0", "0x2C", 0x00000000, 0x00000000, "RW"),
        mkReg("PDATA", "0x4C", 0x00000000, 0x00000000, "RO")
      ]},
      { name: "EXTI", base: "0x40013C00", clockState: "已使能", pinned: false, regs: [
        mkReg("INTEN", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("EVEN", "0x04", 0x00000000, 0x00000000, "RW"),
        mkReg("RISE_TRIG", "0x08", 0x00000000, 0x00000000, "RW"),
        mkReg("FALL_TRIG", "0x0C", 0x00000000, 0x00000000, "RW"),
        mkReg("SWIEV", "0x10", 0x00000000, 0x00000000, "RW"),
        mkReg("PD", "0x14", 0x00000000, 0x00000000, "RC_W1")
      ]},
      { name: "SYSCFG", base: "0x40013800", clockState: "已使能", pinned: false, regs: [
        mkReg("CFG0", "0x00", 0x00000000, 0x00000000, "RW"),
        mkReg("CFG1", "0x04", 0x00000000, 0x00000000, "RW")
      ]}
    ]},
    nrf: { svd: "nRF52840.svd", peripherals: [
      { name: "GPIO0", base: "0x50000000", clockState: "已使能", pinned: true, regs: [mkReg("OUT", "0x504", 0x00002000, 0), mkReg("OUTSET", "0x508", 0x0, 0), mkReg("DIR", "0x514", 0x0000F000, 0)] },
      { name: "TIMER0", base: "0x40008000", clockState: "已使能", pinned: true, regs: [mkReg("TASKS_START", "0x00", 0, 0), mkReg("CC0", "0x540", 0x1000, 0)] }
    ]},
    lpc: { svd: "LPC55S69.svd", peripherals: [
      { name: "CTIMER0", base: "0x40008000", clockState: "已使能", pinned: true, regs: [mkReg("TCR", "0x04", 0x01, 0), mkReg("TC", "0x08", 0x0A40, 0), mkReg("MCR", "0x14", 0x03, 0), mkReg("MR0", "0x18", 0x4000, 0)] },
      { name: "SYSCON", base: "0x40000000", clockState: "已使能", pinned: true, regs: [mkReg("AHBCLKCTRL0", "0x200", 0x000183DF, 0)] }
    ]},
    kinetis: { svd: "MK64FN1M0.svd", peripherals: [
      { name: "FTM0", base: "0x40038000", clockState: "已使能", pinned: true, regs: [mkReg("SC", "0x00", 0x08, 0), mkReg("CNT", "0x04", 0x0820, 0), mkReg("MOD", "0x08", 0xFFFF, 0), mkReg("C0SC", "0x0C", 0x28, 0)] }
    ]},
    imxrt: { svd: "MIMXRT1062.svd", peripherals: [
      { name: "GPT1", base: "0x401EC000", clockState: "已使能", pinned: true, regs: [mkReg("CR", "0x00", 0x00000041, 0), mkReg("CNT", "0x24", 0x14500, 0)] },
      { name: "CCM", base: "0x400FC000", clockState: "已使能", pinned: true, regs: [mkReg("CCGR0", "0x68", 0xFFFFFFFF, 0xFFFFFFFF)] }
    ]},
    sam: { svd: "ATSAMD51.svd", peripherals: [
      { name: "PORT", base: "0x41008000", clockState: "已使能", pinned: true, regs: [mkReg("DIR", "0x00", 0x000000FF, 0), mkReg("OUT", "0x10", 0x00000005, 0)] },
      { name: "TC0", base: "0x42002000", clockState: "已使能", pinned: true, regs: [mkReg("CTRLA", "0x00", 0x02, 0), mkReg("COUNT", "0x14", 0x0244, 0)] }
    ]},
    ti: { svd: "TM4C1294.svd", peripherals: [
      { name: "GPIOA", base: "0x40058000", clockState: "已使能", pinned: true, regs: [mkReg("DIR", "0x400", 0x0F, 0), mkReg("RIS", "0x414", 0x01, 0)] },
      { name: "SYSCTL", base: "0x400FE000", clockState: "已使能", pinned: true, regs: [mkReg("RCGCGPIO", "0x608", 0x01, 0)] }
    ]},
    renesas: { svd: "R7FA4M1.svd", peripherals: [
      { name: "PORT0", base: "0x40040000", clockState: "已使能", pinned: true, regs: [mkReg("PCNTR1", "0x00", 0x00010001, 0)] },
      { name: "GPT0", base: "0x40078000", clockState: "已使能", pinned: true, regs: [mkReg("GTCR", "0x2C", 0x01, 0), mkReg("GTCNT", "0x48", 0x0910, 0)] }
    ]},
    infineon: { svd: "XMC4700.svd", peripherals: [
      { name: "PORT0", base: "0x48028000", clockState: "已使能", pinned: true, regs: [mkReg("OUT", "0x00", 0x00000010, 0)] },
      { name: "CCU40", base: "0x4000C000", clockState: "已使能", pinned: true, regs: [mkReg("GCTRL", "0x00", 0x01, 0)] }
    ]},
    silabs: { svd: "EFR32MG24.svd", peripherals: [
      { name: "TIMER0", base: "0x40010000", clockState: "已使能", pinned: true, regs: [mkReg("CFG", "0x00", 0x01, 0), mkReg("CNT", "0x24", 0x0330, 0)] },
      { name: "CMU", base: "0x40008000", clockState: "已使能", pinned: true, regs: [mkReg("CLKEN0", "0x60", 0x0000000F, 0)] }
    ]}
  };

  function resolveFamily(deviceName) {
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

  function resolveDeviceProfile(deviceName, extraDevices) {
    const name = String(deviceName || "");
    let family = "";
    let matched = false;
    for (const r of SVD_FAMILY_RULES) {
      if (r.re.test(name)) { family = r.family; matched = true; break; }
    }
    if (!matched) {
      const pool = Array.isArray(extraDevices) ? DEVICE_CATALOG.concat(extraDevices) : DEVICE_CATALOG;
      const dev = pool.find(d => d && d.device === name);
      const core = dev ? String(dev.core || "") : "";
      if (dev && /^STMicroelectronics$/i.test(dev.vendor)) {
        if (/M0\+/.test(core)) { family = "stm32f0"; matched = true; }
        else if (/M4/.test(core)) { family = "stm32f4"; matched = true; }
      }
    }
    if (!family || !SVD_FAMILIES[family]) { family = "stm32h7"; matched = false; }
    const fam = SVD_FAMILIES[family];
    // STM32H7R/H7S（H7R3/H7R7/H7S3/H7S7）：按 RM0477 Rev 7 的地址表重建外设清单
    // （APB2 整段搬到 0x4200_0000；个别外设偏移/总线归属不同；H7R/S 不存在的外设剔除；
    //   族库缺失但 H7R/S 实有的外设按同构模板补齐）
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

  return {
    DEVICE_CATALOG,
    SVD_FAMILY_RULES,
    SVD_FAMILIES,
    resolveFamily,
    resolveDeviceProfile
  };
})();

/* ===== v4.13 扩展硬件寄存器库：ARM 内核调试组件 + STM32/GD32 高级外设（模板级位域） ===== */
(function () {
  var D = window.ARM_DATA;
  if (!D || !D.SVD_FAMILIES) return;
  var FAM = D.SVD_FAMILIES;

  var hex = function (n) { return "0x" + Math.round(n).toString(16).toUpperCase().padStart(2, "0"); };
  var BF = function (name, bit, width, desc, enums) { return { name: name, bit: bit, width: width, desc: desc || name, enums: enums || {} }; };
  var R = function (name, off, access, reset, fields) {
    return { name: name, offset: hex(off), val: reset || 0, reset: reset || 0, access: access || "RW", fields: fields || [] };
  };
  var rl = function (rows) {
    return rows.map(function (r) { return R(r[0], r[1], r[2], r[3], r[4]); });
  };
  var seqR = function (prefix, start, count, stride) {
    var out = [];
    for (var i = 0; i < count; i++) out.push(R(prefix + i + "R", start + i * stride, "RW", 0));
    return out;
  };
  var seq = function (prefix, start, count, stride, access, reset) {
    var out = [];
    for (var i = 0; i < count; i++) out.push(R(prefix + i, start + i * stride, access, reset));
    return out;
  };
  var P = function (name, base, regs, pinned) {
    return { name: name, base: base, clockState: "已使能", pinned: !!pinned, regs: regs || [] };
  };
  var install = function (fam, list) {
    var f = FAM[fam];
    if (!f) return;
    var have = {};
    f.peripherals.forEach(function (p) { have[p.name] = 1; });
    list.forEach(function (p) {
      if (!have[p.name]) { f.peripherals.push(p); have[p.name] = 1; }
    });
  };
  var mergeRegs = function (fam, pname, regs) {
    var f = FAM[fam];
    if (!f) return;
    var p = f.peripherals.filter(function (x) { return x.name === pname; })[0];
    if (!p) return;
    var seen = {};
    p.regs.forEach(function (r) { seen[r.name] = 1; });
    regs.forEach(function (r) { if (!seen[r.name]) { p.regs.push(r); seen[r.name] = 1; } });
  };

  // ---- ARM 内核调试组件（全族通用） ----
  var coreDebug = function () {
    return P("CoreDebug", "0xE000EDF0", rl([
      ["DHCSR", 0x00, "RW", 0, [BF("C_DEBUGEN", 0, 1, "调试使能"), BF("C_HALT", 1, 1, "暂停内核"), BF("C_STEP", 2, 1, "单步"), BF("C_MASKINTS", 3, 1, "屏蔽中断"), BF("S_REGRDY", 16, 1, "寄存器就绪", { "0": "忙", "1": "就绪" }), BF("S_HALT", 17, 1, "已暂停"), BF("S_SLEEP", 18, 1, "睡眠中"), BF("S_LOCKUP", 19, 1, "锁定状态（Lockup）")]],
      ["DCRSR", 0x04, "RW", 0, [BF("REGSEL", 0, 7, "寄存器编号"), BF("REGWn", 16, 1, "写选择", { "0": "读", "1": "写" })]],
      ["DCRDR", 0x08, "RW"],
      ["DEMCR", 0x0C, "RW", 0, [BF("VC_CORERESET", 0, 1, "复位向量捕获"), BF("VC_MMERR", 4, 1, "MemManage 捕获"), BF("VC_HARDERR", 10, 1, "HardFault 捕获"), BF("TRCENA", 24, 1, "跟踪使能", { "0": "已关闭", "1": "已使能" })]]
    ]));
  };
  var dwtP = function () {
    return P("DWT", "0xE0001000", rl([
      ["CTRL", 0x00, "RW", 0x40000000, [BF("CYCCNTENA", 0, 1, "周期计数使能"), BF("POSTINIT", 4, 4, "POSTCNT 初值"), BF("POSTPRESET", 8, 4, "POSTCNT 预置"), BF("CYCTAP", 9, 1, "计数抽头"), BF("PCSAMPLENA", 12, 1, "PC 采样使能"), BF("NOCYCCNT", 25, 1, "无 CYCCNT", { "0": "存在", "1": "不存在" }), BF("NOCP", 26, 1, "无计数器", { "0": "存在", "1": "不存在" }), BF("NUMCOMP", 28, 4, "比较器数量")]],
      ["CYCCNT", 0x04, "RW", 0, [BF("CYCCNT", 0, 32, "周期计数")]],
      ["CPICNT", 0x08, "RW", 0, [BF("CPICNT", 0, 8, "额外 CPI 计数")]],
      ["EXCCNT", 0x0C, "RW", 0, [BF("EXCCNT", 0, 8, "异常开销计数")]],
      ["SLEEPCNT", 0x10, "RW", 0, [BF("SLEEPCNT", 0, 8, "睡眠周期计数")]],
      ["LSUCNT", 0x14, "RW", 0, [BF("LSUCNT", 0, 8, "LSU 计数")]],
      ["FOLDCNT", 0x18, "RW", 0, [BF("FOLDCNT", 0, 8, "折返计数")]],
      ["PCSR", 0x1C, "RO", 0, [BF("PCSR", 0, 32, "采样 PC")]]
    ]).concat(seq("COMP", 0x20, 4, 4)).concat(seq("MASK", 0x30, 4, 4)).concat(seq("FUNCTION", 0x40, 4, 4)));
  };
  var itmP = function () {
    return P("ITM", "0xE0000000", seq("PORT", 0x00, 32, 4, "RW", 0).concat(rl([
      ["TER", 0xE00, "RW", 0, [BF("STIM0", 0, 1, "刺激端口 0 使能")]],
      ["TPR", 0xE40, "RW", 0, [BF("TXPRIVPORT", 0, 2, "特权端口"), BF("TXPPRIVPORT", 0, 2, "特权端口掩码")]],
      ["TCR", 0xE80, "RW", 0, [BF("ITMENA", 0, 1, "ITM 使能"), BF("TSENA", 1, 1, "时间戳使能"), BF("SYNCENA", 2, 1, "同步使能"), BF("TXENA", 3, 1, "发送使能"), BF("SWOENA", 4, 1, "SWO 使能")]],
      ["LAR", 0xFB0, "RW", 0, [BF("ACCESS", 0, 32, "解锁键 0xC5ACCE55")]],
      ["LSR", 0xFB4, "RO", 0, [BF("LOCKTYPE", 0, 1, "锁定类型"), BF("LOCKED", 1, 1, "锁定"), BF("PRESENT", 2, 1, "存在"), BF("BYTES", 3, 1, "字节访问"), BF("ACCESS", 4, 1, "访问位")]]
    ])));
  };
  var fpuP = function () {
    return P("FPU", "0xE000EF30", rl([
      ["FPCCR", 0x00, "RW", 0, [BF("LSPACT", 0, 1, "惰性现场保存"), BF("USER", 1, 1, "用户态"), BF("HFRDY", 4, 1, "HardFault 就绪"), BF("MMRDY", 5, 1, "MemManage 就绪"), BF("BFRDY", 6, 1, "BusFault 就绪"), BF("MONRDY", 8, 1, "Monitor 就绪"), BF("LSPEN", 30, 1, "惰性保存使能"), BF("ASPEN", 31, 1, "自动保存使能")]],
      ["FPCAR", 0x04, "RW", 0, [BF("ADDRESS", 0, 32, "现场保存地址（bit1:0 保留）")]],
      ["FPDSCR", 0x08, "RW", 0, [BF("AHP", 26, 1, "默认半精度"), BF("DN", 25, 1, "默认 NaN"), BF("FZ", 24, 1, "默认 Flush-to-zero"), BF("RMode", 22, 2, "默认舍入模式")]],
      ["MVFR0", 0x40, "RO", 0x10110021, [BF("A_SIMD_regs", 0, 4, "S/D 寄存器组"), BF("SinglePrecision", 4, 4, "单精度"), BF("DoublePrecision", 8, 4, "双精度"), BF("FP_excep_trapping", 12, 4, "异常捕获"), BF("Divide", 16, 4, "除法"), BF("Square_root", 20, 4, "开方")]],
      ["MVFR1", 0x44, "RO", 0x11000011, [BF("FTZ_mode", 0, 4, "清零模式"), BF("Default_NaN_mode", 4, 4, "默认 NaN"), BF("Fused_MAC", 24, 4, "融合乘加")]]
    ]));
  };

  // ---- SYSCFG / AFIO ----
  var extiCr = function () {
    return rl([
      ["EXTICR1", 0x08, "RW", 0, [BF("EXTI0", 0, 4, "EXTI0 端口选择", { "0": "PA", "1": "PB", "2": "PC", "3": "PD" }), BF("EXTI1", 4, 4, "EXTI1 端口选择"), BF("EXTI2", 8, 4, "EXTI2 端口选择"), BF("EXTI3", 12, 4, "EXTI3 端口选择")]],
      ["EXTICR2", 0x0C, "RW", 0, [BF("EXTI4", 0, 4, "EXTI4 端口选择"), BF("EXTI5", 4, 4, "EXTI5 端口选择"), BF("EXTI6", 8, 4, "EXTI6 端口选择"), BF("EXTI7", 12, 4, "EXTI7 端口选择")]],
      ["EXTICR3", 0x10, "RW", 0, [BF("EXTI8", 0, 4, "EXTI8 端口选择"), BF("EXTI9", 4, 4, "EXTI9 端口选择"), BF("EXTI10", 8, 4, "EXTI10 端口选择"), BF("EXTI11", 12, 4, "EXTI11 端口选择")]],
      ["EXTICR4", 0x14, "RW", 0, [BF("EXTI12", 0, 4, "EXTI12 端口选择"), BF("EXTI13", 4, 4, "EXTI13 端口选择"), BF("EXTI14", 8, 4, "EXTI14 端口选择"), BF("EXTI15", 12, 4, "EXTI15 端口选择")]]
    ]);
  };
  var syscfgP = function (base, style) {
    var regs = [];
    if (style === "h7" || style === "h5") {
      regs = regs.concat(rl([
        ["MEMRMP", 0x00, "RW", 0, [BF("MEM_MODE", 0, 3, "启动映射", { "0": "主 Flash", "1": "系统 Flash", "2": "SRAM1", "3": "SRAM2" })]],
        ["PMCR", 0x04, "RW", 0, [BF("I2C2_FMP", 4, 1, "I2C2 Fast-mode+"), BF("I2C3_FMP", 6, 1, "I2C3 Fast-mode+"), BF("ETH_SEL", 14, 1, "ETH 接口选择")]],
        ["CCCSR", 0x18, "RW", 0, [BF("EN", 0, 1, "补偿单元使能"), BF("CS", 1, 1, "补偿停止"), BF("READY", 8, 1, "补偿就绪")]],
        ["CCVR", 0x1C, "RO", 0, [BF("NCVR", 0, 12, "参考电压代码")]],
        ["CCCR", 0x20, "RW", 0, [BF("NCC", 0, 4, "NMOS 计数"), BF("PCC", 8, 4, "PMOS 计数"), BF("SW_1V5", 24, 1, "1.5V 开关")]]
      ])).concat(extiCr());
    } else if (style === "g4" || style === "f0") {
      regs = regs.concat(rl([
        ["CFGR1", 0x00, "RW", 0, [BF("MEM_MODE", 0, 3, "启动映射"), BF("PA11_RMP", 19, 3, "PA11/PA12 重映射"), BF("IR_OUT_SEL", 26, 1, "IR_OUT 选择")]],
        ["CFGR2", 0x18, "RW", 0, [BF("LOCK", 0, 1, "锁定"), BF("SPF", 8, 1, "SRAM2 奇偶校验"), BF("PVDL", 2, 1, "PVD 锁定")]]
      ])).concat(extiCr());
    } else {
      regs = regs.concat(rl([
        ["MEMRMP", 0x00, "RW", 0, [BF("MEM_MODE", 0, 3, "启动映射")]],
        ["PMC", 0x04, "RW", 0, [BF("MCLR", 0, 1, "MCLR 使能"), BF("MCLR_DPR", 4, 1, "MCLR 下拉电阻")]]
      ])).concat(extiCr()).concat(rl([
        ["CFGR", 0x1C, "RW", 0, [BF("FMPI2C1_SCL", 6, 1, "FMPI2C SCL 映射"), BF("FMPI2C1_SDA", 7, 1, "FMPI2C SDA 映射")]],
        ["CMPCR", 0x20, "RW", 0, [BF("CMP_PD", 0, 1, "比较器断电", { "0": "掉电", "1": "已使能" }), BF("READY", 8, 1, "稳压器就绪")]]
      ]));
    }
    return P("SYSCFG", base, regs);
  };

  var afioP = function (base) {
    return P("AFIO", base, rl([
      ["EVCR", 0x00, "RW", 0, [BF("PIN", 0, 4, "EVCR 引脚"), BF("PORT", 4, 3, "EVCR 端口"), BF("EVOE", 7, 1, "事件输出使能")]],
      ["MAPR", 0x04, "RW", 0, [BF("SWJ_CFG", 24, 3, "SWJ 配置"), BF("TIM2_REMAP", 8, 2, "TIM2 重映射"), BF("TIM3_REMAP", 10, 2, "TIM3 重映射"), BF("USART1_REMAP", 2, 1, "USART1 重映射"), BF("CAN_REMAP", 13, 2, "CAN 重映射"), BF("MCO", 24, 3, "MCO 输出")]]
    ]).concat(extiCr()).concat(rl([
      ["MAPR2", 0x18, "RW", 0, [BF("FSMC_NADV", 10, 1, "FSMC 地址有效（NADV）"), BF("TIM10_REMAP", 6, 1, "TIM10 重映射"), BF("TIM11_REMAP", 7, 1, "TIM11 重映射"), BF("CAN2_REMAP", 5, 1, "CAN2 重映射")]]
    ])));
  };

  // ---- DBGMCU ----
  var dbgmcuP = function (base, style) {
    var rows = [
      ["IDCODE", 0x00, "RO", 0x10036450, [BF("DEV_ID", 0, 12, "器件 ID"), BF("REV_ID", 16, 16, "版本 ID")]],
      ["CR", 0x04, "RW", 0, [BF("DBG_SLEEP", 0, 1, "调试睡眠"), BF("DBG_STOP", 1, 1, "调试停止"), BF("DBG_STANDBY", 2, 1, "调试待机"), BF("TRACE_IOEN", 5, 1, "跟踪 IO 使能"), BF("DBG_HOLD", 7, 1, "保持调试")]]
    ];
    if (style === "h7" || style === "h5") {
      rows.push(["APB3FZ1", 0x34, "RW", 0, [BF("WWDG1", 6, 1, "WWDG1 冻结")]]);
      rows.push(["APB1LFZ1", 0x3C, "RW", 0, [BF("TIM2", 0, 1, "TIM2 冻结"), BF("TIM3", 1, 1, "TIM3 冻结"), BF("TIM4", 2, 1, "TIM4 冻结"), BF("TIM5", 3, 1, "TIM5 冻结"), BF("TIM6", 4, 1, "TIM6 冻结"), BF("TIM7", 5, 1, "TIM7 冻结"), BF("TIM12", 6, 1, "TIM12 冻结"), BF("TIM13", 7, 1, "TIM13 冻结"), BF("TIM14", 8, 1, "TIM14 冻结"), BF("LPTIM1", 9, 1, "LPTIM1 冻结"), BF("I2C1", 21, 1, "I2C1 冻结"), BF("I2C2", 22, 1, "I2C2 冻结"), BF("I2C3", 23, 1, "I2C3 冻结"), BF("LPTIM2", 30, 1, "LPTIM2 冻结")]]);
      rows.push(["APB1HFZ1", 0x40, "RW", 0, [BF("LPTIM3", 6, 1, "LPTIM3 冻结"), BF("LPTIM4", 7, 1, "LPTIM4 冻结"), BF("LPTIM5", 8, 1, "LPTIM5 冻结"), BF("I2C4", 7, 1, "I2C4 冻结")]]);
      rows.push(["APB2FZ1", 0x44, "RW", 0, [BF("TIM1", 0, 1, "TIM1 冻结"), BF("TIM8", 1, 1, "TIM8 冻结"), BF("TIM15", 2, 1, "TIM15 冻结"), BF("TIM16", 3, 1, "TIM16 冻结"), BF("TIM17", 4, 1, "TIM17 冻结"), BF("HRTIM", 5, 1, "HRTIM 冻结")]]);
      rows.push(["APB4FZ1", 0x54, "RW", 0, [BF("I2C4", 7, 1, "I2C4 冻结"), BF("LPTIM2", 9, 1, "LPTIM2 冻结"), BF("LPTIM3", 10, 1, "LPTIM3 冻结"), BF("LPTIM4", 11, 1, "LPTIM4 冻结"), BF("LPTIM5", 12, 1, "LPTIM5 冻结"), BF("RTC", 16, 1, "RTC 冻结")]]);
    } else {
      rows.push(["APB1_FZ", 0x08, "RW", 0, [BF("DBG_TIM2_STOP", 0, 1, "TIM2 冻结"), BF("DBG_TIM3_STOP", 1, 1, "TIM3 冻结"), BF("DBG_TIM4_STOP", 2, 1, "TIM4 冻结"), BF("DBG_TIM5_STOP", 3, 1, "TIM5 冻结"), BF("DBG_I2C1_SMBUS_TIMEOUT", 21, 1, "I2C1 SMBus 超时")]]);
      rows.push(["APB2_FZ", 0x0C, "RW", 0, [BF("DBG_TIM1_STOP", 0, 1, "TIM1 冻结"), BF("DBG_TIM8_STOP", 1, 1, "TIM8 冻结"), BF("DBG_TIM15_STOP", 2, 1, "TIM15 冻结"), BF("DBG_TIM16_STOP", 3, 1, "TIM16 冻结"), BF("DBG_TIM17_STOP", 4, 1, "TIM17 冻结")]]);
    }
    return P("DBGMCU", base, rl(rows));
  };

  // ---- RTC / TAMP ----
  var rtcP = function (base, style) {
    var rows = [
      ["TR", 0x00, "RW", 0, [BF("PM", 22, 1, "上午/下午", { "0": "AM", "1": "PM" }), BF("HT", 20, 2, "小时十位"), BF("HU", 16, 4, "小时个位"), BF("MNT", 12, 3, "分钟十位"), BF("MNU", 8, 4, "分钟个位"), BF("ST", 4, 3, "秒十位"), BF("SU", 0, 4, "秒个位")]],
      ["DR", 0x04, "RW", 0, [BF("YT", 20, 4, "年十位"), BF("YU", 16, 4, "年个位"), BF("WDU", 13, 3, "星期"), BF("MT", 12, 1, "月十位"), BF("MU", 8, 4, "月个位"), BF("DT", 4, 2, "日十位"), BF("DU", 0, 4, "日个位")]],
      ["SSR", 0x08, "RO", 0, [BF("SS", 0, 16, "亚秒")]],
      [style === "f1" || style === "f4" ? "ISR" : "ICSR", 0x0C, "RW", 0, [BF("WUTWF", 2, 1, "唤醒定时器写允许"), BF("SHPF", 3, 1, "移位操作挂起"), BF("INITS", 4, 1, "初始化状态"), BF("RSF", 5, 1, "寄存器同步标志"), BF("INITF", 6, 1, "初始化模式"), BF("INIT", 7, 1, "初始化请求"), BF("ALRAWF", 0, 1, "闹钟 A 写允许"), BF("ALRBWF", 1, 1, "闹钟 B 写允许")]],
      ["PRER", 0x10, "RW", 0x007F00FF, [BF("PREDIV_A", 16, 7, "异步预分频"), BF("PREDIV_S", 0, 15, "同步预分频")]],
      ["WUTR", 0x14, "RW", 0x0000FFFF, [BF("WUT", 0, 16, "唤醒自动重载")]],
      ["CR", 0x18, "RW", 0, [BF("WUTE", 10, 1, "唤醒定时器使能"), BF("ALRAE", 8, 1, "闹钟 A 使能"), BF("ALRBE", 9, 1, "闹钟 B 使能"), BF("FMT", 6, 1, "12/24 小时制"), BF("BYPSHAD", 5, 1, "绕过影子寄存器"), BF("TSEDGE", 3, 1, "时间戳边沿"), BF("TSE", 11, 1, "时间戳使能")]],
      ["ALRMAR", 0x1C, "RW", 0, [BF("MSK4", 31, 1, "星期掩码"), BF("WDSEL", 30, 1, "星期选择"), BF("MSK3", 23, 1, "小时掩码"), BF("PM", 22, 1, "上午/下午"), BF("HT", 20, 2, "时十位"), BF("HU", 16, 4, "时个位")]],
      ["ALRMBR", 0x20, "RW", 0, [BF("MSK4", 31, 1, "星期掩码"), BF("WDSEL", 30, 1, "星期选择"), BF("MSK3", 23, 1, "小时掩码"), BF("PM", 22, 1, "上午/下午"), BF("HT", 20, 2, "时十位"), BF("HU", 16, 4, "时个位")]],
      ["WPR", 0x24, "WO", 0, [BF("KEY", 0, 8, "写保护键 0xCA/0x53")]],
      ["SHIFTR", 0x28, "WO", 0, [BF("ADD1S", 31, 1, "加 1 秒"), BF("SUBFS", 0, 15, "亚秒减量")]],
      ["TSTR", 0x2C, "RO", 0, [BF("PM", 22, 1, "上午/下午"), BF("HT", 20, 2, "时间戳时十位"), BF("HU", 16, 4, "时间戳时个位")]],
      ["TSDR", 0x30, "RO", 0, [BF("WDU", 13, 3, "时间戳星期"), BF("MT", 12, 1, "时间戳月十位"), BF("MU", 8, 4, "时间戳月个位"), BF("DT", 4, 2, "时间戳日十位"), BF("DU", 0, 4, "时间戳日个位")]],
      ["TSSSR", 0x34, "RO", 0, [BF("SS", 0, 16, "时间戳亚秒")]],
      ["CALR", 0x38, "RW", 0, [BF("CALP", 15, 1, "增加 1 个脉冲"), BF("CALW8", 14, 1, "8 位校准窗口"), BF("CALM", 13, 1, "减 1 个脉冲"), BF("CAL", 0, 9, "校准值")]],
      [style === "h7" || style === "h5" || style === "g4" || style === "f0" ? "TAMPCR" : "TAFCR", 0x3C, "RW", 0, [BF("TAMP1E", 0, 1, "侵入 1 使能"), BF("TAMP2E", 1, 1, "侵入 2 使能"), BF("TAMPIE", 2, 1, "侵入中断使能"), BF("TAMP1TRG", 3, 1, "侵入 1 触发"), BF("TAMP2TRG", 4, 1, "侵入 2 触发")]],
      ["ALRMASSR", 0x40, "RW", 0, [BF("MASKSS", 24, 4, "亚秒掩码"), BF("SS", 0, 15, "亚秒值")]],
      ["ALRMBSSR", 0x44, "RW", 0, [BF("MASKSS", 24, 4, "亚秒掩码"), BF("SS", 0, 15, "亚秒值")]],
      ["OR", 0x4C, "RW", 0, [BF("OUT_RMP", 0, 1, "输出重映射"), BF("TAMP1_RMP", 1, 1, "TAMP1 重映射"), BF("TAMP_TS", 2, 1, "TAMP 时间戳")]]
    ];
    return P("RTC", base, rl(rows).concat(seqR("BKP", 0x50, 32, 4)));
  };
  var tampP = function (base) {
    return P("TAMP", base, rl([
      ["CR1", 0x00, "RW", 0, [BF("TAMP1E", 0, 1, "侵入 1 使能"), BF("TAMP2E", 1, 1, "侵入 2 使能"), BF("TAMP3E", 2, 1, "侵入 3 使能"), BF("ITAMP1E", 16, 1, "内部侵入 1 使能")]],
      ["CR2", 0x04, "RW", 0, [BF("TAMP1TRG", 0, 1, "侵入 1 触发"), BF("TAMP2TRG", 1, 1, "侵入 2 触发"), BF("TAMP3TRG", 2, 1, "侵入 3 触发")]],
      ["FLTCR", 0x0C, "RW", 0, [BF("TAMPFREQ", 0, 3, "滤波采样频率"), BF("TAMPFLT", 3, 2, "滤波计数"), BF("TAMPPRCH", 5, 2, "预充电时长"), BF("TAMPPUDIS", 7, 1, "上拉禁用")]],
      ["IER", 0x2C, "RW", 0, [BF("TAMP1IE", 0, 1, "侵入 1 中断"), BF("TAMP2IE", 1, 1, "侵入 2 中断"), BF("TAMP3IE", 2, 1, "侵入 3 中断")]],
      ["SR", 0x30, "RO", 0, [BF("TAMP1F", 0, 1, "侵入 1 标志"), BF("TAMP2F", 1, 1, "侵入 2 标志"), BF("TAMP3F", 2, 1, "侵入 3 标志")]],
      ["MISR", 0x34, "RO", 0, [BF("TAMP1MF", 0, 1, "侵入 1 屏蔽标志"), BF("TAMP2MF", 1, 1, "侵入 2 屏蔽标志")]],
      ["SCR", 0x38, "RW", 0, [BF("CTAMP1F", 0, 1, "清除侵入 1 标志"), BF("CTAMP2F", 1, 1, "清除侵入 2 标志")]]
    ]).concat(seqR("BKP", 0x100, 8, 4)));
  };

  // ---- DAC / COMP / OPAMP / CRC / RNG ----
  var dacP = function (base) {
    return P("DAC", base, rl([
      ["CR", 0x00, "RW", 0, [BF("EN1", 0, 1, "通道 1 使能"), BF("TEN1", 2, 1, "通道 1 触发使能"), BF("TSEL1", 3, 3, "通道 1 触发选择"), BF("WAVE1", 6, 2, "通道 1 波形"), BF("MAMP1", 8, 4, "通道 1 幅度"), BF("DMAEN1", 12, 1, "通道 1 DMA 使能"), BF("EN2", 16, 1, "通道 2 使能"), BF("TEN2", 18, 1, "通道 2 触发使能"), BF("TSEL2", 19, 3, "通道 2 触发选择"), BF("WAVE2", 22, 2, "通道 2 波形"), BF("MAMP2", 24, 4, "通道 2 幅度"), BF("DMAEN2", 28, 1, "通道 2 DMA 使能")]],
      ["SWTRIGR", 0x04, "WO", 0, [BF("SWTRIG1", 0, 1, "通道 1 软件触发"), BF("SWTRIG2", 1, 1, "通道 2 软件触发")]],
      ["DHR12R1", 0x08, "RW", 0, [BF("DACC1DHR", 0, 12, "通道 1 12 位右对齐")]],
      ["DHR12L1", 0x0C, "RW", 0, [BF("DACC1DHR", 4, 12, "通道 1 12 位左对齐")]],
      ["DHR8R1", 0x10, "RW", 0, [BF("DACC1DHR", 0, 8, "通道 1 8 位数据")]],
      ["DHR12R2", 0x14, "RW", 0, [BF("DACC2DHR", 0, 12, "通道 2 12 位右对齐")]],
      ["DHR12L2", 0x18, "RW", 0, [BF("DACC2DHR", 4, 12, "通道 2 12 位左对齐")]],
      ["DHR8R2", 0x1C, "RW", 0, [BF("DACC2DHR", 0, 8, "通道 2 8 位数据")]],
      ["DHR12RD", 0x20, "RW", 0, [BF("DACC1DHR", 0, 12, "通道 1 数据"), BF("DACC2DHR", 16, 12, "通道 2 数据")]],
      ["DHR12LD", 0x24, "RW", 0, [BF("DACC1DHR", 4, 12, "通道 1 数据"), BF("DACC2DHR", 20, 12, "通道 2 数据")]],
      ["DHR8RD", 0x28, "RW", 0, [BF("DACC1DHR", 0, 8, "通道 1 数据"), BF("DACC2DHR", 8, 8, "通道 2 数据")]],
      ["DOR1", 0x2C, "RO", 0, [BF("DACC1DOR", 0, 12, "通道 1 输出")]],
      ["DOR2", 0x30, "RO", 0, [BF("DACC2DOR", 0, 12, "通道 2 输出")]],
      ["SR", 0x34, "RW", 0, [BF("DMAUDR1", 13, 1, "通道 1 DMA 下溢"), BF("DMAUDR2", 29, 1, "通道 2 DMA 下溢")]],
      ["CCR", 0x38, "RW", 0, [BF("OTRIM1", 0, 5, "通道 1 输出微调"), BF("OTRIM2", 16, 5, "通道 2 输出微调")]],
      ["MCR", 0x3C, "RW", 0, [BF("MODE1", 0, 3, "通道 1 模式"), BF("MODE2", 16, 3, "通道 2 模式")]],
      ["SHSR1", 0x40, "RW", 0, [BF("TSAMPLE1", 0, 10, "通道 1 采样时间")]],
      ["SHSR2", 0x44, "RW", 0, [BF("TSAMPLE2", 0, 10, "通道 2 采样时间")]],
      ["SHHR", 0x48, "RW", 0, [BF("THOLD1", 0, 10, "通道 1 保持时间"), BF("THOLD2", 16, 10, "通道 2 保持时间")]],
      ["SHRR", 0x4C, "RW", 0, [BF("TREFRESH1", 0, 8, "通道 1 刷新时间"), BF("TREFRESH2", 16, 8, "通道 2 刷新时间")]]
    ]));
  };
  var compP = function (base) {
    return P("COMP", base, rl([
      ["CSR", 0x00, "RW", 0, [BF("COMP1EN", 0, 1, "比较器 1 使能"), BF("COMP1_INP", 4, 1, "同相输入选择"), BF("COMP1_OUT", 30, 1, "比较器 1 输出"), BF("COMP2EN", 16, 1, "比较器 2 使能"), BF("COMP2_OUT", 31, 1, "比较器 2 输出")]],
      ["CFGR1", 0x04, "RW", 0, [BF("EN", 0, 1, "比较器使能"), BF("PWRMODE", 2, 2, "功耗模式"), BF("HYST", 4, 2, "迟滞"), BF("BLANKING", 18, 3, "消隐源"), BF("LPTIM_EN", 29, 1, "LPTIM 消隐使能")]],
      ["CFGR2", 0x08, "RW", 0, [BF("INPSEL", 0, 2, "同相输入"), BF("INMSEL", 4, 3, "反相输入"), BF("WINSEL", 8, 7, "窗口输入")]],
      ["SR", 0x0C, "RO", 0, [BF("C1VAL", 0, 1, "比较器 1 当前值"), BF("C2VAL", 1, 1, "比较器 2 当前值")]],
      ["ICFR", 0x10, "WO", 0, [BF("CC1IF", 0, 1, "清除比较器 1 中断"), BF("CC2IF", 1, 1, "清除比较器 2 中断")]],
      ["OR", 0x14, "RW", 0, [BF("AFOP", 0, 7, "比较器输出重映射")]]
    ]));
  };
  var opampP = function (base) {
    return P("OPAMP", base, rl([
      ["CSR", 0x00, "RW", 0, [BF("OPAEN", 0, 1, "运放使能"), BF("OPALP", 1, 1, "低功耗模式"), BF("OPAHSM", 2, 1, "高速模式"), BF("VM_SEL", 4, 2, "反相输入选择"), BF("VP_SEL", 7, 2, "同相输入选择"), BF("CALON", 13, 1, "校准使能"), BF("CALOUT", 15, 1, "校准输出")]],
      ["OTR", 0x04, "RW", 0, [BF("TRIMOFFSETP", 0, 5, "P 沟道偏移校准"), BF("TRIMOFFSETN", 8, 5, "N 沟道偏移校准")]],
      ["HSOTR", 0x08, "RW", 0, [BF("TRIMHSOFFSETP", 0, 5, "高速 P 偏移"), BF("TRIMHSOFFSETN", 8, 5, "高速 N 偏移")]],
      ["LPOTR", 0x0C, "RW", 0, [BF("TRIMLP", 0, 6, "低功耗偏移")]]
    ]));
  };
  var crcP = function (base) {
    return P("CRC", base, rl([
      ["DR", 0x00, "RW", 0xFFFFFFFF, [BF("DR", 0, 32, "数据寄存器")]],
      ["IDR", 0x04, "RW", 0x00000000, [BF("IDR", 0, 32, "独立数据寄存器")]],
      ["CR", 0x08, "RW", 0, [BF("RESET", 0, 1, "复位 CRC 计算"), BF("POLYSIZE", 3, 2, "多项式长度"), BF("REV_IN", 5, 2, "输入反转"), BF("REV_OUT", 7, 1, "输出反转")]],
      ["INIT", 0x10, "RW", 0xFFFFFFFF, [BF("INIT", 0, 32, "初始值")]],
      ["POL", 0x14, "RW", 0x04C11DB7, [BF("POL", 0, 32, "多项式")]]
    ]));
  };
  var rngP = function (base) {
    return P("RNG", base, rl([
      ["CR", 0x00, "RW", 0, [BF("RNGEN", 2, 1, "随机数发生器使能"), BF("IE", 3, 1, "中断使能"), BF("CED", 5, 1, "时钟错误检测"), BF("CONDGEN", 30, 1, "条件生成")]],
      ["SR", 0x04, "RW", 0, [BF("DRDY", 0, 1, "数据就绪"), BF("CECS", 1, 1, "时钟错误"), BF("SECS", 2, 1, "种子错误"), BF("CEIS", 5, 1, "时钟错误中断"), BF("SEIS", 6, 1, "种子错误中断")]],
      ["DR", 0x08, "RO", 0, [BF("RNDATA", 0, 32, "随机数")]],
      ["HTCR", 0x10, "RW", 0, [BF("HTCFG", 0, 32, "健康测试配置")]]
    ]));
  };

  // ---- LPTIM ----
  var lptimP = function (base) {
    return P("LPTIM1", base, rl([
      ["ISR", 0x00, "RO", 0, [BF("CMPM", 0, 1, "比较匹配"), BF("ARRM", 1, 1, "自动重载匹配"), BF("EXTTRIG", 2, 1, "外部触发"), BF("ARROK", 4, 1, "ARR 写完成"), BF("CMPOK", 5, 1, "CMP 写完成"), BF("REPOK", 6, 1, "重复计数写完成")]],
      ["ICR", 0x04, "WO", 0, [BF("CMPMCF", 0, 1, "清除比较匹配"), BF("ARRMCF", 1, 1, "清除重载匹配"), BF("EXTTRIGCF", 2, 1, "清除外部触发"), BF("REPOKCF", 6, 1, "清除重复计数标志")]],
      ["IER", 0x08, "RW", 0, [BF("CMPMIE", 0, 1, "比较匹配中断"), BF("ARRMIE", 1, 1, "重载匹配中断"), BF("EXTTRIGIE", 2, 1, "外部触发中断"), BF("REPOKIE", 6, 1, "重复计数中断")]],
      ["CFGR", 0x0C, "RW", 0, [BF("CKSEL", 0, 1, "时钟源"), BF("CKPOL", 1, 2, "时钟极性"), BF("CKFLT", 3, 2, "时钟滤波"), BF("PRESC", 9, 3, "预分频"), BF("TRGFLT", 6, 2, "触发滤波"), BF("TRIGSEL", 13, 3, "触发选择"), BF("TRIGEN", 17, 2, "触发使能"), BF("TIMOUT", 19, 1, "超时使能"), BF("WAVE", 20, 1, "波形选择"), BF("WAVPOL", 21, 1, "波形极性"), BF("PRELOAD", 22, 1, "预装载"), BF("COUNTMODE", 23, 1, "计数模式"), BF("ENC", 24, 1, "编码模式")]],
      ["CR", 0x10, "RW", 0, [BF("ENABLE", 0, 1, "计数器使能"), BF("SNGSTRT", 1, 1, "单次启动"), BF("COUNT_RST", 2, 1, "计数复位"), BF("RSTARE", 3, 1, "复位后自动重载使能"), BF("CNTSTRT", 2, 1, "连续模式启动")]],
      ["CMP", 0x14, "RW", 0, [BF("CMP", 0, 16, "比较值")]],
      ["ARR", 0x18, "RW", 0, [BF("ARR", 0, 16, "自动重载值")]],
      ["CNT", 0x1C, "RO", 0, [BF("CNT", 0, 16, "计数器")]],
      ["CFGR2", 0x24, "RW", 0, [BF("INSEL", 0, 1, "输入选择"), BF("ICPRE", 1, 2, "输入捕获预分频"), BF("SWPPU", 4, 1, "开关上拉"), BF("TRGHL", 5, 1, "触发高电平有效")]]
    ]));
  };

  // ---- DMAMUX / MDMA / BDMA ----
  var dmamuxExt = function (base) {
    return rl([
      ["CSR", 0x80, "RO", 0, [BF("SOF0", 0, 1, "通道 0 同步溢出"), BF("SOF1", 1, 1, "通道 1 同步溢出")]],
      ["CFR", 0x84, "WO", 0, [BF("CSOF0", 0, 1, "清除通道 0 同步溢出"), BF("CSOF1", 1, 1, "清除通道 1 同步溢出")]],
      ["RG0CR", 0x140, "RW", 0, [BF("SIG", 0, 4, "触发信号"), BF("OIE", 8, 1, "溢出中断使能"), BF("GE", 16, 1, "发生器使能")]],
      ["RG1CR", 0x144, "RW", 0, [BF("SIG", 0, 4, "触发信号"), BF("OIE", 8, 1, "溢出中断使能"), BF("GE", 16, 1, "发生器使能")]],
      ["RGSR", 0x150, "RO", 0, [BF("OF0", 0, 1, "发生器 0 溢出"), BF("OF1", 1, 1, "发生器 1 溢出")]],
      ["RGCFR", 0x154, "WO", 0, [BF("COF0", 0, 1, "清除发生器 0 溢出"), BF("COF1", 1, 1, "清除发生器 1 溢出")]]
    ]);
  };
  var mdmaP = function (base) {
    var regs = rl([["GISR0", 0x00, "RO", 0, [BF("C0F", 0, 1, "通道 0 中断"), BF("C1F", 1, 1, "通道 1 中断"), BF("C2F", 2, 1, "通道 2 中断"), BF("C3F", 3, 1, "通道 3 中断")]]]);
    [0, 1, 2, 3].forEach(function (ch) {
      var b = 0x40 + ch * 0x40;
      regs = regs.concat(rl([
        ["C" + ch + "ISR", b, "RO", 0, [BF("TCIF", 0, 1, "传输完成"), BF("HTIF", 1, 1, "半传输"), BF("TEIF", 2, 1, "传输错误"), BF("TLIF", 3, 1, "传输长度错误"), BF("CTCIF", 4, 1, "通道传输完成")]],
        ["C" + ch + "IFCR", b + 4, "WO", 0, [BF("CTCIF", 0, 1, "清除传输完成"), BF("CTEIF", 2, 1, "清除传输错误"), BF("CTLIF", 3, 1, "清除长度错误")]],
        ["C" + ch + "ESR", b + 8, "RO", 0, [BF("TEA", 0, 7, "传输错误地址"), BF("TED", 8, 1, "传输错误方向"), BF("TEL", 16, 6, "传输错误链接地址")]],
        ["C" + ch + "CR", b + 12, "RW", 0, [BF("EN", 0, 1, "通道使能"), BF("TEIE", 1, 1, "传输错误中断"), BF("CTCIE", 2, 1, "传输完成中断"), BF("DIR", 4, 5, "传输方向"), BF("SRCINC", 9, 2, "源地址增量"), BF("DSTINC", 11, 2, "目的地址增量"), BF("WNP", 16, 1, "写非发布"), BF("BNDT", 0, 1, "块数量传输模式"), BF("SUSP", 31, 1, "通道挂起")]],
        ["C" + ch + "TCR", b + 16, "RW", 0, [BF("SINC", 0, 3, "源增量"), BF("DINC", 4, 3, "目的增量"), BF("SSIZE", 8, 3, "源宽度"), BF("DSIZE", 12, 3, "目的宽度"), BF("TRGM", 20, 2, "触发模式"), BF("PKE", 26, 1, "包使能"), BF("TLEN", 0, 1, "传输长度")]],
        ["C" + ch + "BNDTR", b + 20, "RW", 0, [BF("BNDT", 0, 18, "块数据量"), BF("BRC", 18, 10, "块重复计数"), BF("TBRC", 28, 1, "传输块重复计数")]],
        ["C" + ch + "SAR", b + 24, "RW", 0],
        ["C" + ch + "DAR", b + 28, "RW", 0],
        ["C" + ch + "BRUR", b + 32, "RW", 0, [BF("SUV", 0, 16, "源更新值"), BF("DUV", 16, 16, "目的更新值")]],
        ["C" + ch + "LAR", b + 36, "RW", 0, [BF("LAR", 0, 32, "链接地址寄存器")]],
        ["C" + ch + "TBR", b + 40, "RW", 0, [BF("TSEL", 0, 6, "触发选择"), BF("SBUS", 8, 1, "源总线"), BF("DBUS", 9, 1, "目的总线")]],
        ["C" + ch + "MAR", b + 48, "RW", 0],
        ["C" + ch + "MDR", b + 52, "RW", 0]
      ]));
    });
    return P("MDMA", base, regs);
  };
  var bdmaP = function (base) {
    var regs = rl([
      ["ISR0", 0x00, "RO", 0, [BF("GIF0", 0, 1, "通道 0 全局中断"), BF("TCIF0", 1, 1, "通道 0 传输完成")]],
      ["IFCR0", 0x04, "WO", 0, [BF("CGIF0", 0, 1, "清除通道 0 全局中断"), BF("CTCIF0", 1, 1, "清除通道 0 传输完成")]]
    ]);
    [0, 1].forEach(function (ch) {
      var b = 0x08 + ch * 0x10;
      regs = regs.concat(rl([
        ["C" + ch + "CR", b, "RW", 0, [BF("EN", 0, 1, "通道使能"), BF("TCIE", 1, 1, "传输完成中断"), BF("DIR", 4, 1, "数据方向"), BF("CIRC", 5, 1, "循环模式"), BF("PINC", 6, 1, "外设增量"), BF("MINC", 7, 1, "存储器增量"), BF("PSIZE", 8, 2, "外设宽度"), BF("MSIZE", 10, 2, "存储器宽度")]],
        ["C" + ch + "NDTR", b + 4, "RW", 0, [BF("NDT", 0, 16, "数据传输数量")]],
        ["C" + ch + "PAR", b + 8, "RW", 0],
        ["C" + ch + "M0AR", b + 12, "RW", 0]
      ]));
    });
    return P("BDMA", base, regs);
  };

  // ---- CAN ----
  var canBxP = function (name, base) {
    var regs = rl([
      ["MCR", 0x00, "RW", 0x00010002, [BF("INRQ", 0, 1, "初始化请求"), BF("SLEEP", 1, 1, "睡眠模式"), BF("TXFP", 2, 1, "发送 FIFO 优先级"), BF("RFLM", 3, 1, "接收 FIFO 锁定"), BF("NART", 4, 1, "禁止自动重传"), BF("AWUM", 5, 1, "自动唤醒"), BF("ABOM", 6, 1, "自动离线管理"), BF("TTCM", 7, 1, "时间触发通信"), BF("RESET", 15, 1, "复位"), BF("DBF", 16, 1, "调试冻结")]],
      ["MSR", 0x04, "RW", 0, [BF("INAK", 0, 1, "初始化确认"), BF("SLAK", 1, 1, "睡眠确认"), BF("ERRI", 2, 1, "错误中断"), BF("WKUI", 3, 1, "唤醒中断"), BF("SLAKI", 4, 1, "睡眠中断")]],
      ["TSR", 0x08, "RW", 0, [BF("RQCP0", 0, 1, "请求完成 0"), BF("TXOK0", 1, 1, "发送成功 0"), BF("ALST0", 2, 1, "仲裁丢失 0"), BF("TERR0", 3, 1, "发送错误 0"), BF("ABRQ0", 7, 1, "中止请求 0")]],
      ["RF0R", 0x0C, "RW", 0, [BF("FMP0", 0, 2, "FIFO 挂起消息数"), BF("FULL0", 3, 1, "FIFO 满"), BF("FOVR0", 4, 1, "FIFO 溢出"), BF("RFOM0", 5, 1, "释放 FIFO 输出邮箱")]],
      ["RF1R", 0x10, "RW", 0, [BF("FMP1", 0, 2, "FIFO1 挂起消息数"), BF("FULL1", 3, 1, "FIFO1 满"), BF("FOVR1", 4, 1, "FIFO1 溢出"), BF("RFOM1", 5, 1, "释放 FIFO1 输出邮箱")]],
      ["IER", 0x14, "RW", 0, [BF("TMEIE", 0, 1, "发送邮箱空中断"), BF("FMPIE0", 1, 1, "FIFO0 挂起中断"), BF("FFIE0", 2, 1, "FIFO0 满中断"), BF("FOVIE0", 3, 1, "FIFO0 溢出中断"), BF("FMPIE1", 4, 1, "FIFO1 挂起中断")]],
      ["ESR", 0x18, "RW", 0, [BF("EWGF", 0, 1, "错误警告"), BF("EPVF", 1, 1, "被动错误"), BF("BOFF", 2, 1, "离线"), BF("LEC", 4, 3, "最后错误代码"), BF("TEC", 16, 8, "发送错误计数"), BF("REC", 24, 8, "接收错误计数")]],
      ["BTR", 0x1C, "RW", 0, [BF("BRP", 0, 10, "波特率预分频"), BF("TS1", 16, 4, "时间段 1"), BF("TS2", 20, 3, "时间段 2"), BF("SJW", 24, 2, "重新同步跳变宽度"), BF("LBKM", 30, 1, "环回模式"), BF("SILM", 31, 1, "静默模式")]],
      ["FMR", 0x200, "RW", 0, [BF("FINIT", 0, 1, "过滤器初始化模式"), BF("CAN2", 8, 1, "CAN2 起始过滤器组")]],
      ["FM1R", 0x204, "RW", 0, [BF("FBM0", 0, 1, "过滤器 0 模式"), BF("FBM1", 1, 1, "过滤器 1 模式")]],
      ["FS1R", 0x20C, "RW", 0, [BF("FSC0", 0, 1, "过滤器 0 位宽"), BF("FSC1", 1, 1, "过滤器 1 位宽")]],
      ["FFA1R", 0x214, "RW", 0, [BF("FFA0", 0, 1, "过滤器 0 FIFO 关联"), BF("FFA1", 1, 1, "过滤器 1 FIFO 关联")]],
      ["FA1R", 0x21C, "RW", 0, [BF("FACT0", 0, 1, "过滤器 0 激活"), BF("FACT1", 1, 1, "过滤器 1 激活")]]
    ]);
    regs = regs.concat([
      R("TI0R", 0x180, "RW", 0, [BF("STID", 21, 11, "标准标识符"), BF("EXID", 3, 18, "扩展标识符"), BF("IDE", 2, 1, "标识符选择"), BF("RTR", 1, 1, "远程帧"), BF("TXRQ", 0, 1, "发送请求")]),
      R("TDT0R", 0x184, "RW", 0, [BF("TIME", 16, 16, "时间戳"), BF("TGT", 8, 1, "发送全局时间"), BF("DLC", 0, 4, "数据长度")]),
      R("TDL0R", 0x188, "RW", 0, [BF("DATA3", 24, 8, "数据 3"), BF("DATA2", 16, 8, "数据 2"), BF("DATA1", 8, 8, "数据 1"), BF("DATA0", 0, 8, "数据 0")]),
      R("TDH0R", 0x18C, "RW", 0, [BF("DATA7", 24, 8, "数据 7"), BF("DATA6", 16, 8, "数据 6"), BF("DATA5", 8, 8, "数据 5"), BF("DATA4", 0, 8, "数据 4")]),
      R("RI0R", 0x1B0, "RO", 0, [BF("STID", 21, 11, "标准标识符"), BF("IDE", 2, 1, "标识符选择"), BF("RTR", 1, 1, "远程帧")]),
      R("RDT0R", 0x1B4, "RO", 0, [BF("TIME", 16, 16, "时间戳"), BF("FMI", 8, 8, "过滤器匹配索引"), BF("DLC", 0, 4, "数据长度")]),
      R("RDL0R", 0x1B8, "RO", 0),
      R("RDH0R", 0x1BC, "RO", 0),
      R("F0R1", 0x240, "RW", 0, [BF("FB0", 0, 32, "过滤器 0 位 0")]),
      R("F0R2", 0x244, "RW", 0, [BF("FB1", 0, 32, "过滤器 0 位 1")])
    ]);
    return P(name, base, regs);
  };
  var fdcanP = function (base) {
    return P("FDCAN1", base, rl([
      ["CREL", 0x00, "RO", 0x30000000 | 0x0001, [BF("DAY", 0, 8, "日"), BF("MON", 8, 8, "月"), BF("YEAR", 16, 4, "年"), BF("SUBSTEP", 20, 4, "子步骤"), BF("STEP", 24, 2, "步骤"), BF("REL", 28, 4, "发布版本")]],
      ["ENDN", 0x04, "RO", 0x87654321, [BF("ETV", 0, 32, "端点测试值")]],
      ["DBTP", 0x0C, "RW", 0, [BF("DSJW", 0, 4, "数据重新同步跳变"), BF("DTSEG2", 4, 4, "数据时间段 2"), BF("DTSEG1", 8, 5, "数据时间段 1"), BF("DBRP", 16, 5, "数据波特率预分频"), BF("TDC", 23, 1, "发送延迟补偿")]],
      ["TEST", 0x10, "RW", 0, [BF("LBCK", 4, 1, "环回模式"), BF("TX", 5, 2, "发送引脚"), BF("RX", 7, 1, "接收引脚"), BF("CALM", 8, 1, "静默模式")]],
      ["RWD", 0x14, "RW", 0, [BF("WDC", 0, 8, "看门狗配置"), BF("WDV", 8, 8, "看门狗值")]],
      ["CCCR", 0x18, "RW", 0x00000001, [BF("INIT", 0, 1, "初始化"), BF("CCE", 1, 1, "配置变更使能"), BF("ASM", 2, 1, "受限操作模式"), BF("CSA", 3, 1, "时钟停止确认"), BF("CSR", 4, 1, "时钟停止请求"), BF("MON", 5, 1, "总线监控"), BF("DAR", 6, 1, "禁止自动重传"), BF("TEST", 7, 1, "测试模式"), BF("FDOE", 8, 1, "FD 操作使能"), BF("BRSE", 9, 1, "位速率切换使能"), BF("PXD", 12, 1, "协议异常处理"), BF("EFBI", 13, 1, "边沿过滤总线集成"), BF("TXP", 14, 1, "发送暂停"), BF("NISO", 15, 1, "非 ISO 操作")]],
      ["NBTP", 0x1C, "RW", 0x06000F00, [BF("NTSEG2", 0, 7, "名义时间段 2"), BF("NTSEG1", 8, 8, "名义时间段 1"), BF("NBRP", 16, 9, "名义波特率预分频"), BF("NSJW", 25, 7, "名义重新同步跳变")]],
      ["TSCC", 0x20, "RW", 0, [BF("TSS", 0, 2, "时间戳选择"), BF("TCP", 16, 4, "时间戳计数器预分频")]],
      ["TSCV", 0x24, "RW", 0, [BF("TSC", 0, 16, "时间戳计数器")]],
      ["TOCC", 0x28, "RW", 0, [BF("ETOC", 0, 1, "超时计数器使能"), BF("TOS", 1, 2, "超时选择"), BF("TOP", 16, 16, "超时预分频")]],
      ["TOCV", 0x2C, "RW", 0, [BF("TOC", 0, 16, "超时计数器")]],
      ["ECR", 0x40, "RO", 0, [BF("TEC", 0, 8, "发送错误计数"), BF("REC", 8, 7, "接收错误计数"), BF("RP", 15, 1, "接收被动"), BF("CEL", 16, 8, "CAN 错误日志"), BF("PEC", 24, 8, "协议错误代码"), BF("ELO", 31, 1, "错误日志溢出")]],
      ["PSR", 0x44, "RO", 0x00000707, [BF("LEC", 0, 3, "最后错误代码"), BF("ACT", 3, 3, "CAN 活动"), BF("EP", 5, 1, "错误被动"), BF("EW", 6, 1, "错误警告"), BF("BO", 7, 1, "离线"), BF("DLEC", 8, 3, "数据最后错误代码"), BF("RESI", 11, 1, "重新同步"), BF("RBRS", 12, 1, "位速率切换"), BF("REDL", 13, 1, "边缘过滤")]],
      ["TDCR", 0x48, "RO", 0, [BF("TDCF", 0, 7, "发送延迟补偿过滤"), BF("TDCO", 8, 7, "发送延迟补偿偏移")]],
      ["IR", 0x50, "RW", 0, [BF("RF0N", 0, 1, "接收 FIFO0 新消息"), BF("RF0W", 1, 1, "接收 FIFO0 警告"), BF("RF0F", 2, 1, "接收 FIFO0 满"), BF("RF0L", 3, 1, "接收 FIFO0 丢失"), BF("RF1N", 4, 1, "接收 FIFO1 新消息"), BF("TEF", 15, 1, "发送事件 FIFO")]],
      ["IE", 0x54, "RW", 0, [BF("RF0NE", 0, 1, "接收 FIFO0 新消息中断"), BF("RF0WE", 1, 1, "接收 FIFO0 警告中断"), BF("RF0FE", 2, 1, "接收 FIFO0 满中断"), BF("RF0LE", 3, 1, "接收 FIFO0 丢失中断"), BF("RF1NE", 4, 1, "接收 FIFO1 新消息中断"), BF("TEFE", 15, 1, "发送事件 FIFO 中断")]],
      ["ILS", 0x58, "RW", 0, [BF("RF0LL", 0, 1, "FIFO0 丢失线"), BF("RF1LL", 1, 1, "FIFO1 丢失线"), BF("TEFL", 2, 1, "发送事件线")]],
      ["ILE", 0x5C, "RW", 0, [BF("EINT0", 0, 1, "中断线 0 使能"), BF("EINT1", 1, 1, "中断线 1 使能")]],
      ["GFC", 0x80, "RW", 0, [BF("RRFE", 0, 1, "拒绝远程帧扩展"), BF("RRFS", 1, 1, "拒绝远程帧标准"), BF("ANFS", 2, 1, "接收非匹配标准帧"), BF("ANFE", 3, 1, "接收非匹配扩展帧"), BF("NISO", 15, 1, "非 ISO 操作")]],
      ["SIDFC", 0x84, "RW", 0, [BF("FLSSA", 0, 14, "标准过滤器起始地址"), BF("LSS", 16, 8, "标准过滤器数量")]],
      ["XIDFC", 0x88, "RW", 0, [BF("FLESA", 0, 14, "扩展过滤器起始地址"), BF("LSE", 16, 8, "扩展过滤器数量")]],
      ["XIDAM", 0x8C, "RW", 0x1FFFFFFF, [BF("EIDM", 0, 29, "扩展标识符掩码")]],
      ["HPMS", 0x90, "RW", 0, [BF("BIDX", 0, 6, "缓冲索引"), BF("MSI", 6, 2, "消息存储索引"), BF("FIDX", 8, 7, "过滤器索引"), BF("FLST", 15, 1, "过滤器列表信息"), BF("FDF", 21, 1, "FD 格式"), BF("BRS", 20, 1, "位速率切换"), BF("ESI", 31, 1, "错误状态指示")]],
      ["NDAT1", 0x94, "RW", 0, [BF("ND0", 0, 32, "新数据位")]],
      ["NDAT2", 0x98, "RW", 0, [BF("ND32", 0, 32, "新数据位 32-63")]],
      ["RXF0C", 0xA0, "RW", 0, [BF("F0SA", 0, 14, "FIFO0 起始地址"), BF("F0S", 16, 7, "FIFO0 大小"), BF("F0OM", 24, 1, "FIFO0 操作模式"), BF("F0WM", 25, 2, "FIFO0 水位")]],
      ["RXF0S", 0xA4, "RO", 0, [BF("F0FL", 0, 7, "FIFO0 填充水位"), BF("F0GI", 8, 6, "FIFO0 获取索引"), BF("F0PI", 14, 6, "FIFO0 放置索引"), BF("F0F", 24, 1, "FIFO0 满"), BF("RF0L", 25, 1, "FIFO0 消息丢失")]],
      ["RXF0A", 0xA8, "RW", 0, [BF("F0AI", 0, 6, "FIFO0 确认索引")]],
      ["RXBC", 0xAC, "RW", 0, [BF("RBSA", 0, 14, "接收缓冲起始地址")]],
      ["RXF1C", 0xB0, "RW", 0, [BF("F1SA", 0, 14, "FIFO1 起始地址"), BF("F1S", 16, 7, "FIFO1 大小"), BF("F1OM", 24, 1, "FIFO1 操作模式"), BF("F1WM", 25, 2, "FIFO1 水位")]],
      ["RXF1S", 0xB4, "RO", 0, [BF("F1FL", 0, 7, "FIFO1 填充水位"), BF("F1GI", 8, 6, "FIFO1 获取索引"), BF("F1PI", 14, 6, "FIFO1 放置索引"), BF("F1F", 24, 1, "FIFO1 满"), BF("RF1L", 25, 1, "FIFO1 消息丢失")]],
      ["RXF1A", 0xB8, "RW", 0, [BF("F1AI", 0, 6, "FIFO1 确认索引")]],
      ["RXESC", 0xBC, "RW", 0, [BF("F0DS", 0, 3, "FIFO0 数据区大小"), BF("F1DS", 4, 3, "FIFO1 数据区大小"), BF("RBDS", 8, 3, "接收缓冲数据区大小")]],
      ["TXBC", 0xC0, "RW", 0, [BF("TBSA", 0, 14, "发送缓冲起始地址"), BF("NDTB", 16, 6, "发送缓冲数量"), BF("TFQS", 24, 6, "发送 FIFO/队列大小"), BF("TFQM", 30, 1, "发送 FIFO/队列模式")]],
      ["TXFQS", 0xC4, "RO", 0, [BF("TFFL", 0, 6, "发送 FIFO 空位"), BF("TFGI", 8, 5, "发送 FIFO 获取索引"), BF("TFQPI", 16, 5, "发送队列放置索引"), BF("TFQF", 21, 1, "发送 FIFO/队列满")]],
      ["TXESC", 0xC8, "RW", 0, [BF("TBDS", 0, 3, "发送缓冲数据区大小")]],
      ["TXBRP", 0xCC, "RO", 0, [BF("TRP", 0, 32, "发送请求挂起")]],
      ["TXBAR", 0xD0, "RW", 0, [BF("AR", 0, 32, "添加请求")]],
      ["TXBCR", 0xD4, "RW", 0, [BF("CR", 0, 32, "取消请求")]],
      ["TXBTO", 0xD8, "RO", 0, [BF("TO", 0, 32, "发送发生")]],
      ["TXBCF", 0xDC, "RO", 0, [BF("CF", 0, 32, "发送取消完成")]],
      ["TXBTIE", 0xE0, "RW", 0, [BF("TIE", 0, 32, "发送中断使能")]],
      ["TXBCIE", 0xE4, "RW", 0, [BF("CFIE", 0, 32, "取消完成中断使能")]],
      ["TXEFC", 0xF0, "RW", 0, [BF("EFSA", 0, 14, "事件 FIFO 起始地址"), BF("EFS", 16, 6, "事件 FIFO 大小"), BF("EFWM", 24, 6, "事件 FIFO 水位")]],
      ["TXEFS", 0xF4, "RO", 0, [BF("EFFL", 0, 6, "事件 FIFO 填充水位"), BF("EFGI", 8, 5, "事件 FIFO 获取索引"), BF("EFPI", 16, 5, "事件 FIFO 放置索引"), BF("EFF", 21, 1, "事件 FIFO 满")]],
      ["TXEFA", 0xF8, "RW", 0, [BF("EFAI", 0, 5, "事件 FIFO 确认索引")]]
    ]));
  };

  // ---- USB ----
  var usbFsP = function (base) {
    var regs = [];
    for (var i = 0; i < 8; i++) regs.push(R("EP" + i + "R", i * 4, "RW", 0));
    regs = regs.concat(rl([
      ["CNTR", 0x40, "RW", 0, [BF("FRES", 0, 1, "强制复位"), BF("PDWN", 1, 1, "掉电"), BF("LP_MODE", 2, 1, "低功耗模式"), BF("FSUSP", 3, 1, "强制挂起"), BF("RESUME", 4, 1, "恢复"), BF("L1REQ", 7, 1, "L1 请求"), BF("ESOFM", 8, 1, "期望 SOF 中断"), BF("SOFM", 9, 1, "SOF 中断"), BF("RESETM", 10, 1, "复位中断"), BF("SUSPM", 11, 1, "挂起中断"), BF("WKUPM", 12, 1, "唤醒中断"), BF("ERRM", 13, 1, "错误中断"), BF("PMAOVRM", 14, 1, "PMA 溢出中断"), BF("CTRM", 15, 1, "正确传输中断")]],
      ["ISTR", 0x44, "RW", 0, [BF("EP_ID", 0, 4, "端点 ID"), BF("DIR", 4, 1, "方向"), BF("ESOF", 8, 1, "期望 SOF"), BF("SOF", 9, 1, "帧起始（SOF）"), BF("RESET", 10, 1, "复位"), BF("SUSP", 11, 1, "挂起"), BF("WKUP", 12, 1, "唤醒"), BF("ERR", 13, 1, "错误"), BF("PMAOVR", 14, 1, "PMA 溢出"), BF("CTR", 15, 1, "正确传输")]],
      ["FNR", 0x48, "RO", 0, [BF("FN", 0, 11, "帧号"), BF("LSOF", 11, 2, "丢失 SOF"), BF("LCK", 13, 1, "锁定"), BF("RXDM", 14, 1, "接收数据未同步"), BF("RXDP", 15, 1, "接收数据 PID")]],
      ["DADDR", 0x4C, "RW", 0, [BF("ADD", 0, 7, "设备地址"), BF("EF", 7, 1, "使能功能")]],
      ["BTABLE", 0x50, "RW", 0, [BF("BTABLE", 3, 13, "缓冲区表地址")]],
      ["LPMCSR", 0x54, "RW", 0, [BF("LPMEN", 0, 1, "LPM 使能"), BF("LPMACK", 1, 1, "LPM 确认"), BF("REMWAKE", 3, 1, "远程唤醒")]],
      ["BCDR", 0x58, "RW", 0, [BF("BCDEN", 0, 1, "电池充电检测使能"), BF("DCDEN", 1, 1, "数据接触检测"), BF("PDEN", 2, 1, "主设备检测"), BF("SDEN", 3, 1, "会话结束检测"), BF("DPPU", 15, 1, "DP 上拉")]]
    ]));
    return P("USB", base, regs);
  };
  var usbOtgP = function (base) {
    var regs = rl([
      ["GOTGCTL", 0x000, "RW", 0, [BF("SRQSCSR", 0, 1, "会话请求"), BF("ASESSVLD", 3, 1, "A 会话有效"), BF("BSESSVLD", 6, 1, "B 会话有效"), BF("HNPEN", 9, 1, "HNP 使能"), BF("SRPEN", 10, 1, "SRP 使能")]],
      ["GOTGINT", 0x004, "RW", 0, [BF("SEDET", 2, 1, "会话结束检测"), BF("SRSSCHG", 8, 1, "会话请求改变"), BF("HNPDET", 9, 1, "HNP 检测")]],
      ["GAHBCFG", 0x008, "RW", 0, [BF("GINT", 0, 1, "全局中断使能"), BF("TXFELVL", 7, 1, "发送 FIFO 空电平"), BF("PTXFELVL", 8, 1, "周期发送 FIFO 空电平"), BF("DMAEN", 5, 1, "DMA 使能")]],
      ["GUSBCFG", 0x00C, "RW", 0x00000A00, [BF("TOCAL", 0, 3, "超时校准"), BF("PHYSEL", 6, 1, "PHY 选择"), BF("SRPCAP", 8, 1, "SRP 能力"), BF("HNPCAP", 9, 1, "HNP 能力"), BF("TRDT", 10, 4, "USB 周转时间"), BF("FDMOD", 29, 1, "强制设备模式"), BF("FHMOD", 30, 1, "强制主机模式")]],
      ["GRSTCTL", 0x010, "RW", 0, [BF("CSRST", 0, 1, "内核软复位"), BF("HSRST", 1, 1, "主机软复位"), BF("RXFFLSH", 4, 1, "接收 FIFO 刷新"), BF("TXFFLSH", 5, 1, "发送 FIFO 刷新"), BF("TXFNUM", 6, 5, "发送 FIFO 编号"), BF("AHBIDL", 31, 1, "AHB 空闲")]],
      ["GINTSTS", 0x014, "RW", 0, [BF("CMOD", 0, 1, "当前模式"), BF("MMIS", 1, 1, "模式失配"), BF("OTGINT", 2, 1, "OTG 中断"), BF("SOF", 3, 1, "帧起始（SOF）"), BF("RXFLVL", 4, 1, "接收 FIFO 非空"), BF("USBRST", 12, 1, "USB 复位"), BF("ENUMDNE", 13, 1, "枚举完成"), BF("USBSUSP", 11, 1, "USB 挂起"), BF("WKUINT", 31, 1, "唤醒中断")]],
      ["GINTMSK", 0x018, "RW", 0],
      ["GRXSTSR", 0x01C, "RO", 0, [BF("EPNUM", 0, 4, "端点号"), BF("BCNT", 4, 11, "字节数"), BF("DPID", 15, 2, "数据 PID"), BF("PKTSTS", 17, 4, "包状态"), BF("FRMNUM", 21, 4, "帧号")]],
      ["GRXSTSP", 0x020, "RO", 0],
      ["GRXFSIZ", 0x024, "RW", 0x00000200, [BF("RXFD", 0, 16, "接收 FIFO 深度")]],
      ["GNPTXFSIZ", 0x028, "RW", 0x02000200, [BF("NPTXFSA", 0, 16, "非周期发送 FIFO 起始"), BF("NPTXFD", 16, 16, "非周期发送 FIFO 深度")]],
      ["HNPTXSTS", 0x02C, "RO", 0, [BF("NPTXFSPCAVAIL", 0, 16, "可用空间"), BF("NPTXQSPCAVAIL", 16, 4, "队列空间"), BF("NPTXQTOP", 24, 7, "队列顶")]],
      ["GCCFG", 0x038, "RW", 0, [BF("PWRDWN", 16, 1, "掉电"), BF("NOVBUSSENS", 21, 1, "VBUS 检测"), BF("SOFOUTEN", 20, 1, "SOF 输出使能")]],
      ["CID", 0x03C, "RO", 0x00001200, [BF("PRODUCT_ID", 0, 32, "产品 ID")]],
      ["HPTXFSIZ", 0x100, "RW", 0, [BF("PTXFSIZ", 0, 16, "周期发送 FIFO 深度"), BF("PTXFSA", 16, 16, "周期发送 FIFO 起始")]],
      ["DIEPTXF1", 0x104, "RW", 0],
      ["HCFG", 0x400, "RW", 0, [BF("FSLSPCS", 0, 1, "全速/低速 PHY 时钟"), BF("FSLSS", 1, 1, "全速/低速选择"), BF("ENA32PS", 2, 1, "32 位 PHY")]],
      ["HFIR", 0x404, "RW", 0x0000EA60, [BF("FRIVL", 0, 16, "帧间隔")]],
      ["HFNUM", 0x408, "RO", 0, [BF("FRNUM", 0, 16, "帧号"), BF("FTREM", 16, 16, "帧剩余时间")]],
      ["HPTXSTS", 0x410, "RO", 0],
      ["HAINT", 0x414, "RO", 0],
      ["HAINTMSK", 0x418, "RW", 0],
      ["HPRT", 0x440, "RW", 0, [BF("PCSTS", 0, 1, "端口连接"), BF("PCDET", 1, 1, "连接检测"), BF("PENA", 2, 1, "端口使能"), BF("PENCHNG", 3, 1, "使能变更"), BF("POCCHNG", 5, 1, "过流变更"), BF("PRST", 8, 1, "端口复位"), BF("PSUSP", 7, 1, "端口挂起"), BF("PLSTS", 16, 3, "端口线状态"), BF("PPWR", 12, 1, "端口电源")]],
      ["HCCHAR0", 0x500, "RW", 0, [BF("MPS", 0, 11, "最大包长"), BF("EPNUM", 11, 4, "端点号"), BF("EPDIR", 15, 1, "端点方向"), BF("LSDEV", 17, 1, "低速设备"), BF("EPTYPE", 18, 2, "端点类型"), BF("MC", 20, 2, "多计数"), BF("CNAK", 26, 1, "清除 NAK"), BF("ODDFRM", 29, 1, "奇数帧"), BF("CHDIS", 30, 1, "通道禁用"), BF("CHENA", 31, 1, "通道使能")]],
      ["HCINT0", 0x508, "RW", 0, [BF("XFRC", 0, 1, "传输完成"), BF("CHH", 1, 1, "通道暂停"), BF("STALL", 3, 1, "STALL 响应"), BF("NAK", 4, 1, "NAK 响应"), BF("TXERR", 7, 1, "发送错误"), BF("BBERR", 8, 1, "Babble 错误"), BF("DTERR", 9, 1, "数据翻转错误"), BF("FRMOR", 10, 1, "帧溢出")]],
      ["HCINTMSK0", 0x50C, "RW", 0],
      ["HCTSIZ0", 0x510, "RW", 0, [BF("XFRSIZ", 0, 19, "传输大小"), BF("PKTCNT", 19, 10, "包计数"), BF("DPID", 29, 2, "数据 PID")]],
      ["HCDMA0", 0x514, "RW", 0, [BF("DMAADDR", 0, 32, "DMA 地址")]],
      ["DCFG", 0x800, "RW", 0, [BF("DSPD", 0, 2, "设备速度"), BF("NZLSOHSK", 2, 1, "非零长度状态握手"), BF("DAD", 4, 7, "设备地址"), BF("PFIVL", 11, 2, "周期帧间隔"), BF("EPMIS", 23, 5, "端点信息")]],
      ["DCTL", 0x804, "RW", 0, [BF("RWUSIG", 0, 1, "远程唤醒信号"), BF("SDIS", 1, 1, "软断开"), BF("GINSTS", 2, 1, "全局非周期 IN 状态"), BF("GONSTS", 3, 1, "全局非周期 OUT 状态"), BF("TCTL", 4, 3, "测试控制"), BF("SGNPKT", 7, 1, "信号包")]],
      ["DSTS", 0x808, "RO", 0, [BF("SUSPSTS", 0, 1, "挂起状态"), BF("ENUMSPD", 1, 2, "枚举速度"), BF("EERR", 3, 1, "错误"), BF("FNSOF", 8, 14, "帧号/SOF")]],
      ["DIEPMSK", 0x810, "RW", 0],
      ["DOEPMSK", 0x814, "RW", 0],
      ["DAINT", 0x818, "RO", 0],
      ["DAINTMSK", 0x81C, "RW", 0],
      ["DIEPCTL0", 0x900, "RW", 0x00008000, [BF("MPS", 0, 11, "最大包长"), BF("USBAEP", 15, 1, "USB 活动端点"), BF("EPENA", 31, 1, "端点使能"), BF("EPDIS", 30, 1, "端点禁用"), BF("SNAK", 27, 1, "设置 NAK"), BF("CNAK", 26, 1, "清除 NAK"), BF("TXFNUM", 22, 4, "发送 FIFO 编号"), BF("STALL", 21, 1, "STALL 响应"), BF("EPTYPE", 18, 2, "端点类型")]],
      ["DIEPINT0", 0x908, "RW", 0],
      ["DIEPTSIZ0", 0x910, "RW", 0, [BF("XFRSIZ", 0, 7, "传输大小"), BF("PKTCNT", 19, 2, "包计数")]],
      ["DIEPDMA0", 0x914, "RW", 0],
      ["DTXFSTS0", 0x918, "RO", 0, [BF("TXFSTS", 0, 16, "发送 FIFO 空间")]],
      ["DOEPCTL0", 0xB00, "RW", 0, [BF("MPS", 0, 11, "最大包长"), BF("USBAEP", 15, 1, "USB 活动端点"), BF("EPENA", 31, 1, "端点使能"), BF("EPDIS", 30, 1, "端点禁用"), BF("SNAK", 27, 1, "设置 NAK"), BF("CNAK", 26, 1, "清除 NAK"), BF("STALL", 21, 1, "STALL 响应"), BF("EPTYPE", 18, 2, "端点类型")]],
      ["DOEPINT0", 0xB08, "RW", 0],
      ["DOEPTSIZ0", 0xB10, "RW", 0, [BF("XFRSIZ", 0, 7, "传输大小"), BF("PKTCNT", 19, 1, "包计数"), BF("STUPCNT", 29, 2, "准备计数")]],
      ["DOEPDMA0", 0xB14, "RW", 0],
      ["PCGCCTL", 0xE00, "RW", 0, [BF("STPPCLK", 0, 1, "停止 PHY 时钟"), BF("GATEHCLK", 1, 1, "门控 AHB 时钟"), BF("PHYSUSP", 4, 1, "PHY 挂起")]]
    ]);
    return P("USB_OTG_FS", base, regs);
  };

  // ---- ETH ----
  var ethP = function (base) {
    return P("ETH", base, rl([
      ["MACCR", 0x0000, "RW", 0x00008000, [BF("RE", 2, 1, "接收使能"), BF("TE", 3, 1, "发送使能"), BF("DC", 4, 1, "解激活"), BF("BL", 5, 2, "退避限制"), BF("APCS", 7, 1, "自动填充/CRC 剥离"), BF("RD", 9, 1, "重试禁用"), BF("IPCO", 10, 1, "IP 校验和卸载"), BF("DM", 11, 1, "双工模式"), BF("LM", 12, 1, "回环模式"), BF("FES", 14, 1, "速度"), BF("CSD", 16, 1, "载波侦听禁用"), BF("IFG", 17, 3, "帧间隔")]],
      ["MACFFR", 0x0004, "RW", 0, [BF("PM", 0, 1, "混杂模式"), BF("HU", 1, 1, "单播哈希"), BF("HM", 2, 1, "组播哈希"), BF("DAIF", 3, 1, "丢弃所有入站帧"), BF("PCF", 5, 1, "通过控制帧"), BF("SAF", 9, 1, "源地址过滤"), BF("RA", 31, 1, "接收所有")]],
      ["MACHTHR", 0x0008, "RW", 0],
      ["MACHTLR", 0x000C, "RW", 0],
      ["MACMIIAR", 0x0010, "RW", 0, [BF("MB", 0, 1, "MII 忙"), BF("MW", 1, 1, "MII 写"), BF("CR", 2, 3, "时钟范围"), BF("MR", 6, 5, "MII 寄存器"), BF("PA", 11, 5, "PHY 地址")]],
      ["MACMIIDR", 0x0014, "RW", 0, [BF("MD", 0, 16, "MII 数据")]],
      ["MACFCR", 0x0018, "RW", 0, [BF("FCB_BPA", 0, 1, "暂停帧控制"), BF("TFE", 1, 1, "发送流控使能"), BF("RFCE", 2, 1, "接收流控使能"), BF("UPFD", 3, 1, "单播暂停帧检测"), BF("PLT", 4, 2, "暂停低阈值"), BF("ZQPD", 7, 1, "零配额暂停禁用")]],
      ["MACVLANTR", 0x001C, "RW", 0],
      ["MACRWUFFR", 0x0028, "RW", 0],
      ["MACPMTCSR", 0x002C, "RW", 0, [BF("PD", 0, 1, "掉电"), BF("MPE", 1, 1, "魔术包使能"), BF("WFE", 2, 1, "唤醒帧使能"), BF("MPR", 5, 1, "魔术包接收"), BF("WFR", 6, 1, "唤醒帧接收")]],
      ["MACSR", 0x0038, "RO", 0, [BF("PMTS", 3, 1, "PMT 状态"), BF("MMCS", 4, 1, "MMC 状态"), BF("MMCRS", 5, 1, "MMC 接收状态"), BF("MMCTS", 6, 1, "MMC 发送状态")]],
      ["MACIMR", 0x003C, "RW", 0, [BF("PMTIM", 3, 1, "PMT 中断屏蔽"), BF("TSTIM", 9, 1, "时间戳中断屏蔽")]],
      ["MACA0HR", 0x0040, "RW", 0x0010FFFF, [BF("MO", 0, 16, "MAC 地址高 16 位")]],
      ["MACA0LR", 0x0044, "RW", 0xFFFFFFFF, [BF("MACA0L", 0, 32, "MAC 地址低 32 位")]],
      ["MACA1HR", 0x0048, "RW", 0x0010FFFF],
      ["MACA1LR", 0x004C, "RW", 0xFFFFFFFF],
      ["MACA2HR", 0x0050, "RW", 0x0010FFFF],
      ["MACA2LR", 0x0054, "RW", 0xFFFFFFFF],
      ["MACA3HR", 0x0058, "RW", 0x0010FFFF],
      ["MACA3LR", 0x005C, "RW", 0xFFFFFFFF],
      ["DMABMR", 0x1000, "RW", 0x00020100, [BF("SWR", 0, 1, "软复位"), BF("DA", 1, 1, "DMA 仲裁"), BF("DSL", 2, 5, "描述符跳过长度"), BF("PBL", 8, 6, "突发长度"), BF("USP", 23, 1, "使用独立 PBL"), BF("RDP", 16, 6, "接收 DMA PBL"), BF("FB", 16, 1, "固定突发"), BF("AAB", 25, 1, "地址对齐使能")]],
      ["DMATPDR", 0x1004, "RW", 0, [BF("TPD", 0, 32, "发送轮询需求")]],
      ["DMARPDR", 0x1008, "RW", 0, [BF("RPD", 0, 32, "接收轮询需求")]],
      ["DMARDLAR", 0x100C, "RW", 0, [BF("SRL", 0, 32, "接收描述符列表地址")]],
      ["DMATDLAR", 0x1010, "RW", 0, [BF("STL", 0, 32, "发送描述符列表地址")]],
      ["DMASR", 0x1014, "RW", 0, [BF("TS", 0, 1, "发送状态"), BF("TPS", 1, 1, "发送处理停止"), BF("TBUS", 2, 1, "发送缓冲不可用"), BF("TJTS", 3, 1, "发送完成"), BF("ROS", 4, 1, "接收溢出"), BF("TUS", 5, 1, "发送下溢"), BF("RWS", 6, 1, "接收看门狗"), BF("RBUS", 7, 1, "接收缓冲不可用"), BF("RPSS", 8, 1, "接收处理停止"), BF("RPS", 9, 1, "接收完成"), BF("NIS", 16, 1, "正常中断摘要"), BF("AIS", 15, 1, "异常中断摘要")]],
      ["DMAOMR", 0x1018, "RW", 0, [BF("SR", 1, 1, "启动/停止接收"), BF("ST", 13, 1, "启动/停止发送"), BF("OSF", 2, 1, "操作第二帧"), BF("RTC", 3, 2, "接收阈值控制"), BF("FUGF", 6, 1, "刷新未完成帧"), BF("TSF", 21, 1, "发送存储转发")]],
      ["DMAIER", 0x101C, "RW", 0],
      ["DMAMFBOCR", 0x1020, "RW", 0],
      ["DMACHTDR", 0x1048, "RO", 0],
      ["DMACHRDR", 0x104C, "RO", 0],
      ["DMACHTBAR", 0x1050, "RO", 0],
      ["DMACHRBAR", 0x1054, "RO", 0]
    ]));
  };

  // ---- SDMMC / SAI / I2S ----
  var sdmmcP = function (base) {
    return P("SDMMC1", base, rl([
      ["POWER", 0x00, "RW", 0, [BF("PWRCTRL", 0, 2, "电源控制", { "0": "断电", "3": "上电" })]],
      ["CLKCR", 0x04, "RW", 0, [BF("CLKDIV", 0, 8, "时钟分频"), BF("CLKEN", 8, 1, "时钟使能"), BF("WIDBUS", 11, 2, "总线宽度"), BF("NEGEDGE", 13, 1, "负边沿"), BF("HWFC_EN", 14, 1, "硬件流控使能")]],
      ["ARG", 0x08, "RW", 0, [BF("CMDARG", 0, 32, "命令参数")]],
      ["CMD", 0x0C, "RW", 0, [BF("CMDINDEX", 0, 6, "命令索引"), BF("WAITRESP", 6, 2, "等待响应"), BF("WAITINT", 8, 1, "等待中断"), BF("WAITPEND", 9, 1, "等待结束"), BF("CPSMEN", 10, 1, "命令通路使能"), BF("SDIOSuspend", 11, 1, "SDIO 挂起")]],
      ["RESPCMD", 0x10, "RO", 0, [BF("RESPCMD", 0, 6, "响应命令索引")]],
      ["RESP1", 0x14, "RO", 0],
      ["RESP2", 0x18, "RO", 0],
      ["RESP3", 0x1C, "RO", 0],
      ["RESP4", 0x20, "RO", 0],
      ["DTIMER", 0x24, "RW", 0, [BF("DATATIME", 0, 32, "数据超时")]],
      ["DLEN", 0x28, "RW", 0, [BF("DATALENGTH", 0, 25, "数据长度")]],
      ["DCTRL", 0x2C, "RW", 0, [BF("DTEN", 0, 1, "数据传输使能"), BF("DTDIR", 1, 1, "传输方向"), BF("DTBLOCKSIZE", 4, 4, "块大小"), BF("DMAEN", 12, 1, "DMA 使能"), BF("RWSTART", 8, 1, "读写启动"), BF("SDIOEN", 11, 1, "SDIO 模式使能")]],
      ["DCOUNT", 0x30, "RO", 0, [BF("DATACOUNT", 0, 25, "数据计数")]],
      ["STA", 0x34, "RO", 0x00000000, [BF("CCRCFAIL", 0, 1, "命令响应 CRC 失败"), BF("DCRCFAIL", 1, 1, "数据 CRC 失败"), BF("CTIMEOUT", 2, 1, "命令超时"), BF("DTIMEOUT", 3, 1, "数据超时"), BF("TXUNDERR", 4, 1, "发送下溢"), BF("RXOVERR", 5, 1, "接收溢出"), BF("CMDREND", 6, 1, "命令响应结束"), BF("CMDSENT", 7, 1, "命令已发送"), BF("DATAEND", 8, 1, "数据结束"), BF("CMDACT", 11, 1, "命令活动"), BF("TXACT", 12, 1, "发送活动"), BF("RXACT", 13, 1, "接收活动")]],
      ["ICR", 0x38, "RW", 0],
      ["MASK", 0x3C, "RW", 0],
      ["IDMACTRL", 0x50, "RW", 0, [BF("IDMAEN", 0, 1, "IDMA 使能"), BF("IDMABMODE", 1, 1, "双缓冲模式")]],
      ["IDMABSIZE", 0x54, "RW", 0, [BF("IDMABSIZE", 0, 13, "IDMA 缓冲大小")]],
      ["IDMABASE0", 0x58, "RW", 0, [BF("IDMABASE0", 0, 32, "IDMA 缓冲 0 地址")]],
      ["IDMABASE1", 0x5C, "RW", 0, [BF("IDMABASE1", 0, 32, "IDMA 缓冲 1 地址")]],
      ["FIFO", 0x80, "RW", 0, [BF("FIFODATA", 0, 32, "读写 FIFO")]]
    ]));
  };
  var saiP = function (base) {
    var regs = rl([["GCR", 0x00, "RW", 0, [BF("SYNCIN", 0, 2, "同步输入"), BF("SYNCOUT", 4, 2, "同步输出")]]]);
    [["A", 0x04], ["B", 0x24]].forEach(function (b) {
      var o = b[1], p = b[0];
      regs = regs.concat(rl([
        [p + "CR1", o, "RW", 0, [BF("MODE", 0, 2, "音频模块模式"), BF("PRTCFG", 2, 2, "协议配置"), BF("DS", 5, 3, "数据大小"), BF("LSBFIRST", 8, 1, "低位优先"), BF("CKSTR", 9, 1, "时钟选通"), BF("MONO", 12, 1, "单声道"), BF("MOE", 13, 1, "输出使能"), BF("OUTDRIV", 19, 1, "输出驱动"), BF("SAIEN", 16, 1, "音频模块使能")]],
        [p + "CR2", o + 4, "RW", 0, [BF("FTH", 0, 3, "FIFO 阈值"), BF("FFLUSH", 3, 1, "FIFO 刷新"), BF("TRIS", 4, 1, "FS 极性"), BF("MUTE", 5, 1, "静音"), BF("MUTECNT", 7, 6, "静音计数")]],
        [p + "FRCR", o + 8, "RW", 0, [BF("FRL", 0, 8, "帧长度"), BF("FSALL", 8, 7, "帧同步有效电平长度"), BF("FSDEF", 16, 1, "帧同步定义")]],
        [p + "SLOTR", o + 12, "RW", 0, [BF("FBOFF", 0, 5, "首位偏移"), BF("SLOTSZ", 6, 2, "槽大小"), BF("NBSLOT", 8, 4, "槽数量"), BF("SLOTEN", 16, 16, "槽使能")]],
        [p + "IM", o + 16, "RW", 0],
        [p + "SR", o + 20, "RO", 0, [BF("OVRUDR", 0, 1, "溢出/下溢"), BF("FREQ", 2, 1, "帧同步频率错误"), BF("WCKCFG", 3, 1, "错误时钟配置"), BF("MUTEDET", 4, 1, "静音检测"), BF("AFSDET", 5, 1, "帧同步提前检测")]],
        [p + "CLRFR", o + 24, "WO", 0],
        [p + "DR", o + 28, "RW", 0, [BF("DATA", 0, 32, "数据")]]
      ]));
    });
    return P("SAI1", base, regs);
  };
  var i2sRegs = function () {
    return rl([
      ["I2SCFGR", 0x1C, "RW", 0, [BF("I2SMOD", 11, 1, "I2S 模式"), BF("I2SE", 10, 1, "I2S 使能"), BF("I2SCFG", 8, 2, "I2S 配置"), BF("PCMSYNC", 7, 1, "PCM 同步"), BF("CKPOL", 3, 1, "时钟极性"), BF("CHLEN", 4, 1, "通道长度"), BF("DATLEN", 5, 2, "数据长度")]],
      ["I2SPR", 0x20, "RW", 0x00000002, [BF("MCKOE", 9, 1, "MCO 输出使能"), BF("ODD", 8, 1, "奇分频"), BF("I2SDIV", 0, 8, "I2S 分频")]]
    ]);
  };

  // ---- 显示 / 摄像头 ----
  var ltdcP = function (base) {
    return P("LTDC", base, rl([
      ["SSCR", 0x008, "RW", 0, [BF("VSH", 0, 11, "垂直同步高度"), BF("HSW", 16, 10, "水平同步宽度")]],
      ["BPCR", 0x00C, "RW", 0, [BF("AVBP", 0, 11, "垂直后沿"), BF("AHBP", 16, 10, "水平后沿")]],
      ["AWCR", 0x010, "RW", 0, [BF("AAH", 0, 11, "有效高度"), BF("AAW", 16, 10, "有效宽度")]],
      ["TWCR", 0x014, "RW", 0, [BF("TOTALH", 0, 11, "总高度"), BF("TOTALW", 16, 10, "总宽度")]],
      ["GCR", 0x018, "RW", 0, [BF("LTDCEN", 0, 1, "LTDC 使能"), BF("DEN", 16, 1, "抖动使能"), BF("PCPOL", 12, 1, "像素时钟极性"), BF("DEPOL", 13, 1, "数据使能极性"), BF("VSPOL", 14, 1, "垂直同步极性"), BF("HSPOL", 15, 1, "水平同步极性")]],
      ["SRCR", 0x024, "RW", 0, [BF("IMR", 0, 1, "立即重载")]],
      ["BCCR", 0x02C, "RW", 0, [BF("BCBLUE", 0, 8, "背景蓝"), BF("BCGREEN", 8, 8, "背景绿"), BF("BCRED", 16, 8, "背景红")]],
      ["IER", 0x034, "RW", 0],
      ["ISR", 0x038, "RO", 0, [BF("LIF", 0, 1, "行中断"), BF("FUIF", 1, 1, "FIFO 下溢"), BF("TERRIF", 2, 1, "传输错误"), BF("RRIF", 3, 1, "寄存器重载完成")]],
      ["ICR", 0x03C, "RW", 0],
      ["LIPCR", 0x040, "RW", 0, [BF("LIPOS", 0, 11, "行中断位置")]],
      ["CPSR", 0x044, "RO", 0, [BF("CYPOS", 0, 16, "当前 Y 位置"), BF("CXPOS", 16, 16, "当前 X 位置")]],
      ["CDSR", 0x048, "RO", 0, [BF("VHS", 0, 1, "垂直同步"), BF("HHS", 1, 1, "水平同步"), BF("VS", 2, 1, "垂直状态"), BF("HS", 3, 1, "水平状态")]],
      ["L1CR", 0x084, "RW", 0, [BF("LEN", 0, 1, "层使能"), BF("COLKEN", 1, 1, "色键使能"), BF("CLUTEN", 4, 1, "CLUT 使能")]],
      ["L1WHPCR", 0x088, "RW", 0],
      ["L1WVPCR", 0x08C, "RW", 0],
      ["L1CKCR", 0x090, "RW", 0, [BF("CKRED", 0, 8, "色键红"), BF("CKGREEN", 8, 8, "色键绿"), BF("CKBLUE", 16, 8, "色键蓝")]],
      ["L1PFCR", 0x094, "RW", 0, [BF("PF", 0, 3, "像素格式")]],
      ["L1CACR", 0x098, "RW", 0, [BF("CONSTA", 0, 8, "恒定 Alpha")]],
      ["L1DCCR", 0x09C, "RW", 0, [BF("DCBLUE", 0, 8, "默认蓝"), BF("DCGREEN", 8, 8, "默认绿"), BF("DCRED", 16, 8, "默认红"), BF("DCALPHA", 24, 8, "默认 Alpha")]],
      ["L1BFCR", 0x0A0, "RW", 0, [BF("BF1", 0, 3, "混合因子 1"), BF("BF2", 8, 3, "混合因子 2")]],
      ["L1CFBAR", 0x0AC, "RW", 0, [BF("CFBADD", 0, 32, "颜色帧缓冲地址")]],
      ["L1CFBLR", 0x0B0, "RW", 0, [BF("CFBLL", 0, 13, "行长度"), BF("CFBP", 16, 13, "行间距")]],
      ["L1CFBLNR", 0x0B4, "RW", 0, [BF("CFBLNBR", 0, 11, "行数")]],
      ["L1CLUTWR", 0x0C4, "WO", 0, [BF("CLUTADD", 24, 8, "CLUT 地址"), BF("RED", 16, 8, "红"), BF("GREEN", 8, 8, "绿"), BF("BLUE", 0, 8, "蓝")]]
    ]));
  };
  var dma2dP = function (base) {
    return P("DMA2D", base, rl([
      ["CR", 0x00, "RW", 0, [BF("START", 0, 1, "启动"), BF("SUSP", 1, 1, "挂起"), BF("ABORT", 2, 1, "中止"), BF("TEIE", 8, 1, "传输错误中断"), BF("TCIE", 9, 1, "传输完成中断"), BF("TWIE", 10, 1, "传输水位中断"), BF("MODE", 16, 2, "模式", { "0": "寄存器→存储器", "1": "存储器→存储器", "2": "存储器→存储器（带 PFC）", "3": "存储器→存储器（带混合）" })]],
      ["ISR", 0x04, "RO", 0, [BF("TEIF", 0, 1, "传输错误"), BF("TCIF", 1, 1, "传输完成"), BF("TWIF", 2, 1, "传输水位"), BF("CAEIF", 3, 1, "CLUT 访问错误"), BF("CTCIF", 4, 1, "CLUT 传输完成")]],
      ["IFCR", 0x08, "RW", 0],
      ["FGMAR", 0x0C, "RW", 0, [BF("MA", 0, 32, "前景存储地址")]],
      ["FGOR", 0x10, "RW", 0, [BF("LO", 0, 14, "前景行偏移")]],
      ["BGMAR", 0x14, "RW", 0],
      ["BGOR", 0x18, "RW", 0],
      ["FGPFCCR", 0x1C, "RW", 0, [BF("CM", 0, 4, "颜色模式"), BF("CCM", 4, 1, "CLUT 颜色模式"), BF("START", 5, 1, "CLUT 开始"), BF("CS", 6, 2, "CLUT 大小"), BF("ALPHA", 24, 8, "Alpha 值")]],
      ["FGCOLR", 0x20, "RW", 0],
      ["BGPFCCR", 0x24, "RW", 0],
      ["BGCOLR", 0x28, "RW", 0],
      ["FGCMAR", 0x2C, "RW", 0, [BF("MA", 0, 32, "前景 CLUT 地址")]],
      ["BGCMAR", 0x30, "RW", 0],
      ["OPFCCR", 0x34, "RW", 0, [BF("CM", 0, 3, "输出颜色模式")]],
      ["OCOLR", 0x38, "RW", 0],
      ["OMAR", 0x3C, "RW", 0, [BF("MA", 0, 32, "输出存储地址")]],
      ["OOR", 0x40, "RW", 0, [BF("LO", 0, 14, "输出行偏移")]],
      ["NLR", 0x44, "RW", 0, [BF("NL", 0, 16, "行数"), BF("PL", 16, 14, "每行像素数")]],
      ["LWR", 0x48, "RW", 0, [BF("LW", 0, 14, "行水量")]],
      ["AMTCR", 0x4C, "RW", 0, [BF("EN", 0, 1, "死区使能"), BF("DT", 8, 8, "死区时长")]]
    ]));
  };
  var dcmiP = function (base) {
    return P("DCMI", base, rl([
      ["CR", 0x00, "RW", 0, [BF("CAPTURE", 0, 1, "捕获使能"), BF("CM", 1, 1, "捕获模式"), BF("CROP", 2, 1, "裁剪使能"), BF("JPEG", 3, 1, "JPEG 格式"), BF("PCKPOL", 5, 1, "像素时钟极性"), BF("HSPOL", 6, 1, "水平同步极性"), BF("VSPOL", 7, 1, "垂直同步极性"), BF("EDM", 10, 2, "扩展数据模式"), BF("FCRC", 8, 2, "帧捕获速率")]],
      ["SR", 0x04, "RO", 0, [BF("HSYNC", 0, 1, "水平同步"), BF("VSYNC", 1, 1, "垂直同步"), BF("FNE", 2, 1, "FIFO 非空"), BF("DRDY", 3, 1, "数据就绪")]],
      ["RIS", 0x08, "RO", 0, [BF("FRAME", 0, 1, "帧结束"), BF("OVR", 1, 1, "溢出"), BF("ERR", 2, 1, "同步错误"), BF("VSYNC", 3, 1, "垂直同步")]],
      ["IER", 0x0C, "RW", 0],
      ["MIS", 0x10, "RO", 0],
      ["ICR", 0x14, "RW", 0],
      ["ESCR", 0x18, "RW", 0, [BF("FSC", 0, 8, "帧起始码"), BF("LSC", 8, 8, "行起始码"), BF("LEC", 16, 8, "行结束码")]],
      ["ESUR", 0x1C, "RW", 0, [BF("FSU", 0, 16, "帧起始偏移"), BF("LSU", 16, 16, "行起始偏移")]],
      ["CWSTRT", 0x20, "RW", 0, [BF("HOFFSET", 0, 14, "水平偏移"), BF("VSTAR", 16, 13, "垂直起始")]],
      ["CWSIZE", 0x24, "RW", 0, [BF("CAPCNT", 0, 14, "捕获数量"), BF("VLINE", 16, 14, "垂直行数")]],
      ["DR", 0x28, "RO", 0, [BF("DR", 0, 32, "数据")]]
    ]));
  };
  var pssiP = function (base) {
    return P("PSSI", base, rl([
      ["CR", 0x00, "RW", 0, [BF("CKPOL", 6, 1, "时钟极性"), BF("DEPOL", 7, 1, "数据使能极性"), BF("RDYPOL", 8, 1, "就绪极性"), BF("EDM", 10, 2, "扩展数据模式"), BF("ENABLE", 0, 1, "PSSI 使能")]],
      ["SR", 0x04, "RO", 0, [BF("RDR", 1, 1, "读数据就绪"), BF("OVR", 2, 1, "溢出")]],
      ["RIS", 0x08, "RO", 0],
      ["IER", 0x0C, "RW", 0],
      ["MIS", 0x10, "RO", 0],
      ["ICR", 0x14, "RW", 0],
      ["DR", 0x28, "RO", 0, [BF("DATA", 0, 32, "数据")]]
    ]));
  };
  var crypP = function (base) {
    return P("CRYP", base, rl([
      ["CR", 0x00, "RW", 0, [BF("ALGODIR", 2, 1, "算法方向"), BF("ALGOMODE", 3, 4, "算法模式"), BF("DATATYPE", 8, 2, "数据类型"), BF("KEYLEN", 16, 2, "密钥长度"), BF("FFLUSH", 14, 1, "FIFO 刷新"), BF("CRYPEN", 15, 1, "加密使能"), BF("GCM_CCMPH", 16, 3, "GCM/CCM 阶段"), BF("REV_IN", 8, 2, "输入反转"), BF("REV_OUT", 16, 1, "输出反转")]],
      ["SR", 0x04, "RO", 0, [BF("BUSY", 4, 1, "忙"), BF("OFFU", 3, 1, "输出 FIFO 满"), BF("OFNE", 2, 1, "输出 FIFO 非空"), BF("IFNF", 1, 1, "输入 FIFO 未满")]],
      ["DIN", 0x08, "RW", 0, [BF("DATAIN", 0, 32, "输入数据")]],
      ["DOUT", 0x0C, "RO", 0, [BF("DATAOUT", 0, 32, "输出数据")]],
      ["IMSCR", 0x10, "RW", 0],
      ["RISR", 0x14, "RO", 0],
      ["MISR", 0x18, "RO", 0],
      ["K0LR", 0x20, "WO", 0],
      ["K0RR", 0x24, "WO", 0],
      ["K1LR", 0x28, "WO", 0],
      ["K1RR", 0x2C, "WO", 0],
      ["K2LR", 0x30, "WO", 0],
      ["K2RR", 0x34, "WO", 0],
      ["K3LR", 0x38, "WO", 0],
      ["K3RR", 0x3C, "WO", 0],
      ["IV0LR", 0x40, "RW", 0],
      ["IV0RR", 0x44, "RW", 0],
      ["IV1LR", 0x48, "RW", 0],
      ["IV1RR", 0x4C, "RW", 0]
    ]));
  };
  var hashP = function (base) {
    return P("HASH", base, rl([
      ["CR", 0x00, "RW", 0, [BF("INIT", 2, 1, "初始化"), BF("DMAE", 3, 1, "DMA 使能"), BF("DATATYPE", 4, 2, "数据类型"), BF("MODE", 6, 1, "模式"), BF("ALGO", 7, 2, "算法")]],
      ["DIN", 0x04, "RW", 0, [BF("DATAIN", 0, 32, "输入数据")]],
      ["STR", 0x08, "RW", 0, [BF("NBLW", 0, 5, "有效位数量"), BF("DCAL", 8, 1, "摘要计算")]],
      ["HR0", 0x0C, "RO", 0x00000000, [BF("H0", 0, 32, "摘要 0")]],
      ["HR1", 0x10, "RO", 0],
      ["HR2", 0x14, "RO", 0],
      ["HR3", 0x18, "RO", 0],
      ["HR4", 0x1C, "RO", 0],
      ["HR5", 0x20, "RO", 0],
      ["HR6", 0x24, "RO", 0],
      ["HR7", 0x28, "RO", 0],
      ["IMR", 0x2C, "RW", 0],
      ["SR", 0x30, "RO", 0, [BF("DINIS", 0, 1, "数据输入中断"), BF("DCIS", 1, 1, "摘要计算完成"), BF("BUSY", 3, 1, "忙")]],
      ["CSR0", 0xF8, "RW", 0, [BF("CSR0", 0, 32, "上下文交换 0")]]
    ]));
  };
  var dfsdmP = function (base) {
    var regs = [];
    [0, 1].forEach(function (ch) {
      var b = ch * 0x20;
      regs = regs.concat(rl([
        ["CH" + ch + "CFGR1", b + 0x00, "RW", 0, [BF("SITP", 0, 2, "串行接口类型"), BF("SPICKSEL", 2, 2, "串行时钟选择"), BF("SCDEN", 5, 1, "短路线检测"), BF("CKABEN", 6, 1, "时钟缺席检测"), BF("SCNP", 8, 1, "输入数据不采样"), BF("DATPACK", 12, 2, "数据打包"), BF("DATMPX", 14, 2, "数据复用")]],
        ["CH" + ch + "CFGR2", b + 0x04, "RW", 0, [BF("DTRBS", 0, 5, "数据右侧位"), BF("OFFSET", 8, 24, "偏移校准")]],
        ["CH" + ch + "AWSCDR", b + 0x08, "RW", 0, [BF("SCDT", 0, 8, "短路线检测阈值"), BF("BKSCD", 8, 4, "断线检测"), BF("AWFOSR", 16, 5, "模拟看门狗滤波")]],
        ["CH" + ch + "WDATR", b + 0x0C, "RO", 0, [BF("WDATA", 0, 16, "看门狗数据")]],
        ["CH" + ch + "DATINR", b + 0x10, "RW", 0, [BF("INDAT0", 0, 16, "输入数据 0"), BF("INDAT1", 16, 16, "输入数据 1")]]
      ]));
    });
    [0].forEach(function (f) {
      var b = 0x60 + f * 0x40;
      regs = regs.concat(rl([
        ["FLT" + f + "CR1", b + 0x00, "RW", 0, [BF("DFEN", 0, 1, "数字滤波器使能"), BF("JSWSTART", 1, 1, "注入启动"), BF("JSYNC", 3, 1, "注入同步"), BF("JSCAN", 4, 1, "注入扫描"), BF("JDMAEN", 5, 1, "注入 DMA 使能"), BF("JEXTSEL", 8, 5, "注入外部触发"), BF("JEXTEN", 13, 2, "注入触发使能"), BF("RSWSTART", 17, 1, "常规启动"), BF("RCONT", 18, 1, "连续模式"), BF("RDMAEN", 21, 1, "常规 DMA 使能"), BF("FAST", 29, 1, "快速模式")]],
        ["FLT" + f + "CR2", b + 0x04, "RW", 0, [BF("FORD", 0, 3, "滤波器阶数"), BF("FOSR", 8, 10, "过采样比"), BF("IOSR", 16, 8, "积分过采样比")]],
        ["FLT" + f + "ISR", b + 0x08, "RO", 0, [BF("JEOC", 0, 1, "注入转换完成"), BF("JOVR", 1, 1, "注入溢出"), BF("REOC", 2, 1, "常规转换完成"), BF("ROVR", 3, 1, "常规溢出"), BF("AWDF", 4, 1, "模拟看门狗")]],
        ["FLT" + f + "ICR", b + 0x0C, "RW", 0],
        ["FLT" + f + "JCHGR", b + 0x10, "RW", 0, [BF("JCHG", 0, 8, "注入通道组")]],
        ["FLT" + f + "FCR", b + 0x14, "RW", 0, [BF("FCR", 0, 32, "滤波器配置")]],
        ["FLT" + f + "JDATAR", b + 0x18, "RO", 0, [BF("JDATA", 8, 24, "注入数据"), BF("JDATACH", 0, 3, "注入通道")]],
        ["FLT" + f + "RDATAR", b + 0x1C, "RO", 0, [BF("RDATA", 8, 24, "常规数据"), BF("RPEND", 0, 1, "常规数据待处理")]]
      ]));
    });
    return P("DFSDM1", base, regs);
  };
  var cecP = function (base) {
    return P("CEC", base, rl([
      ["CR", 0x00, "RW", 0, [BF("CECEN", 0, 1, "CEC 使能"), BF("TXSOM", 1, 1, "发送起始字节"), BF("TXEOM", 2, 1, "发送结束字节")]],
      ["CFGR", 0x04, "RW", 0, [BF("SFT", 0, 3, "信号自由时间"), BF("RBTFE", 3, 1, "接收失锁"), BF("SBRESTP", 4, 1, "停止位生成"), BF("SBRBPE", 6, 3, "位周期误差"), BF("OAR", 8, 15, "自身地址"), BF("LBPEGEN", 6, 1, "长位周期错误生成"), BF("BRESTP", 5, 1, "停止位生成使能")]],
      ["TXDR", 0x08, "RW", 0, [BF("TXD", 0, 8, "发送数据")]],
      ["RXDR", 0x0C, "RO", 0, [BF("RXD", 0, 8, "接收数据")]],
      ["ISR", 0x10, "RW", 0, [BF("RXBR", 0, 1, "接收缓冲就绪"), BF("RXEND", 1, 1, "接收结束"), BF("RXOVR", 2, 1, "接收溢出"), BF("BRE", 3, 1, "位上升错误"), BF("SBE", 4, 1, "起始位错误"), BF("LBPE", 5, 1, "长位周期错误"), BF("TXEND", 6, 1, "发送结束"), BF("TXUDR", 7, 1, "发送欠载"), BF("TXERR", 8, 1, "发送错误")]],
      ["IER", 0x14, "RW", 0]
    ]));
  };
  var cordicP = function (base) {
    return P("CORDIC", base, rl([
      ["CSR", 0x00, "RW", 0, [BF("FUNC", 0, 4, "功能"), BF("PRECISION", 4, 4, "精度"), BF("SCALE", 8, 3, "缩放"), BF("NARGS", 11, 1, "参数个数"), BF("NRES", 13, 1, "结果个数"), BF("RESSIZE", 19, 1, "结果大小"), BF("ARGSIZE", 20, 1, "参数大小"), BF("RRDY", 31, 1, "结果就绪")]],
      ["WDATA", 0x04, "WO", 0, [BF("ARG", 0, 32, "参数")]],
      ["RDATA", 0x08, "RO", 0, [BF("RES", 0, 32, "结果")]]
    ]));
  };
  var fmacP = function (base) {
    return P("FMAC", base, rl([
      ["X1BUFCFG", 0x00, "RW", 0, [BF("X1BUFSE", 0, 4, "起始地址"), BF("X1BUFF", 8, 8, "满阈值"), BF("X1BUFEN", 31, 1, "缓冲使能")]],
      ["X2BUFCFG", 0x04, "RW", 0],
      ["YBUFCFG", 0x08, "RW", 0],
      ["PARAM", 0x0C, "RW", 0, [BF("PARAM", 0, 32, "系数")]],
      ["CR", 0x10, "RW", 0, [BF("RI", 0, 1, "复位", { "0": "复位", "1": "运行" }), BF("SAT", 1, 1, "饱和"), BF("NEG", 12, 1, "取负"), BF("WMR", 13, 1, "写读顺序"), BF("CLIP", 14, 1, "截断"), BF("FUNC", 15, 5, "函数"), BF("P", 21, 1, "输入格式")]],
      ["SR", 0x14, "RO", 0, [BF("SAT", 0, 1, "饱和标志"), BF("YOVF", 1, 1, "Y 缓冲溢出")]],
      ["WDATA", 0x18, "WO", 0, [BF("WDATA", 0, 32, "写数据")]],
      ["RDATA", 0x1C, "RO", 0, [BF("RDATA", 0, 32, "读数据")]]
    ]));
  };

  // ---- 装配：全族内核调试组件 ----
  var core = [coreDebug(), dwtP(), itmP(), fpuP()];
  Object.keys(FAM).forEach(function (fam) { install(fam, core); });

  // ---- stm32h7 ----
  install("stm32h7", [
    dbgmcuP("0x5C001000", "h7"), rtcP("0x58004000", "h7"),
    dacP("0x40007400"), compP("0x58001000"), opampP("0x40009000"), crcP("0x58024C00"), rngP("0x48021800"),
    lptimP("0x58002400"), mdmaP("0x58000000"), bdmaP("0x58025400"), fdcanP("0x4000A000"),
    usbOtgP("0x40080000"), ethP("0x40028000"), sdmmcP("0x52007000"), saiP("0x58005400"),
    ltdcP("0x50001000"), dma2dP("0x52001000"), dcmiP("0x48020000"), pssiP("0x48020400"),
    crypP("0x48021000"), hashP("0x48021400"), dfsdmP("0x40017400"), cecP("0x40006C00"),
    cordicP("0x48023000"), fmacP("0x40024000")
  ]);
  mergeRegs("stm32h7", "SYSCFG", syscfgP("0x58000400", "h7").regs);
  mergeRegs("stm32h7", "DMAMUX1", dmamuxExt("0x40020800"));
  mergeRegs("stm32h7", "SPI1", i2sRegs());

  // ---- stm32h5 ----
  install("stm32h5", [
    dbgmcuP("0x44024000", "h5"), rtcP("0x40025000", "h5"), tampP("0x44025000"),
    dacP("0x40005800"), compP("0x4000C000"), opampP("0x40009000"), crcP("0x40023000"), rngP("0x420F0800"),
    lptimP("0x44002400"), mdmaP("0x40020000"), fdcanP("0x4000A400"), usbOtgP("0x40080000"),
    ethP("0x40028000"), sdmmcP("0x42009000"), saiP("0x40015400"), ltdcP("0x40016800"),
    dma2dP("0x4002B000"), dcmiP("0x42020000"), pssiP("0x42020400"), hashP("0x420C0400"),
    cordicP("0x40023000"), fmacP("0x40024000")
  ]);
  mergeRegs("stm32h5", "SYSCFG", syscfgP("0x44004000", "h5").regs);
  mergeRegs("stm32h5", "SPI1", i2sRegs());

  // ---- stm32g4 ----
  install("stm32g4", [
    dbgmcuP("0xE0042000", "g4"), rtcP("0x40002800", "g4"), tampP("0x40002400"),
    dacP("0x50000800"), compP("0x40010200"), opampP("0x40010300"), crcP("0x40023000"), rngP("0x50060800"),
    lptimP("0x40007C00"), fdcanP("0x40006400"), usbOtgP("0x40080000"), saiP("0x40015400"),
    cordicP("0x40023000"), fmacP("0x40024000")
  ]);
  install("stm32g4", [syscfgP("0x40010000", "g4")]);
  mergeRegs("stm32g4", "DMAMUX1", dmamuxExt("0x40020800"));
  mergeRegs("stm32g4", "SPI1", i2sRegs());

  // ---- stm32f4 ----
  install("stm32f4", [
    dbgmcuP("0xE0042000", "f4"), rtcP("0x40002800", "f4"),
    dacP("0x40007400"), crcP("0x40023000"), rngP("0x50060800"), lptimP("0x40002400"),
    canBxP("CAN1", "0x40006400"), usbOtgP("0x50000000"), ethP("0x40028000"), sdmmcP("0x40012C00"),
    saiP("0x40015800"), ltdcP("0x40016800"), dma2dP("0x4002B000"), dcmiP("0x50050000"),
    crypP("0x50060000"), hashP("0x50060400"), dfsdmP("0x40017400"), cecP("0x40006C00")
  ]);
  mergeRegs("stm32f4", "SYSCFG", syscfgP("0x40013800", "f4").regs);
  mergeRegs("stm32f4", "SPI1", i2sRegs());

  // ---- stm32f1 ----
  install("stm32f1", [
    dbgmcuP("0xE0042000", "f1"), rtcP("0x40002800", "f1"),
    dacP("0x40007400"), crcP("0x40023000"), canBxP("CAN1", "0x40006400"),
    usbFsP("0x40005C00")
  ]);
  mergeRegs("stm32f1", "AFIO", afioP("0x40010000").regs);
  mergeRegs("stm32f1", "SPI1", i2sRegs());

  // ---- stm32f0 ----
  install("stm32f0", [
    dbgmcuP("0x40015800", "f0"), rtcP("0x40002800", "f0"), tampP("0x40007C00"),
    dacP("0x40007400"), compP("0x4001001C"), crcP("0x40023000"), lptimP("0x40007C00"),
    usbFsP("0x40005C00")
  ]);
  mergeRegs("stm32f0", "SYSCFG", syscfgP("0x40010000", "f0").regs);
  mergeRegs("stm32f0", "SPI1", i2sRegs());

  // ---- gd32 ----
  install("gd32", [
    dbgmcuP("0xE0042000", "gd32"), rtcP("0x40002800", "f4"),
    dacP("0x40007400"), crcP("0x40023000"), canBxP("CAN0", "0x40006400"), usbFsP("0x40005C00")
  ]);
  mergeRegs("gd32", "SYSCFG", extiCr());
})();
// ---- v4.14 GPIO 端口补全：GPIOA ~ GPIOF 全端口 + 完整寄存器组（按族命名体系） ----
(function () {
  var F = window.ARM_DATA.SVD_FAMILIES;
  var mk = function (name, offset, access, fields, reset) {
    return { name: name, offset: offset, val: 0, reset: reset === undefined ? 0 : reset, access: access, fields: fields };
  };
  var per = function (prefix, n, width, desc, enums) {
    var out = [];
    for (var i = 0; i < n; i++) {
      var f = { name: prefix + i, bit: i * width, width: width, desc: desc + " " + i };
      if (enums) f.enums = enums;
      out.push(f);
    }
    return out;
  };
  var MODE = { "0": "输入", "1": "输出", "2": "复用", "3": "模拟" };
  var OT = { "0": "推挽", "1": "开漏" };
  var SPEED = { "0": "低速", "1": "中速", "2": "高速", "3": "超高速" };
  var PULL = { "0": "无上下拉", "1": "上拉", "2": "下拉", "3": "保留" };
  var setReset = function (arr, base) {
    return arr.map(function (f) { f.bit += base; return f; });
  };
  var styleModer = function () {
    return [
      mk("MODER", "0x00", "RW", per("MODER", 16, 2, "端口模式", MODE), 0xFFFFFFFF),
      mk("OTYPER", "0x04", "RW", per("OT", 16, 1, "输出类型", OT), 0),
      mk("OSPEEDR", "0x08", "RW", per("OSPEEDR", 16, 2, "输出速度", SPEED), 0x0C000000),
      mk("PUPDR", "0x0C", "RW", per("PUPDR", 16, 2, "上拉/下拉", PULL), 0x64000000),
      mk("IDR", "0x10", "RO", per("IDR", 16, 1, "输入数据"), 0),
      mk("ODR", "0x14", "RW", per("ODR", 16, 1, "输出数据"), 0),
      mk("BSRR", "0x18", "WO", per("BS", 16, 1, "置位").concat(setReset(per("BR", 16, 1, "复位"), 16)), 0),
      mk("LCKR", "0x1C", "RW", per("LCK", 16, 1, "锁定").concat([{ name: "LCKK", bit: 16, width: 1, desc: "锁定密钥" }]), 0),
      mk("AFRL", "0x20", "RW", per("AFRL", 8, 4, "复用功能"), 0),
      mk("AFRH", "0x24", "RW", per("AFRH", 8, 4, "复用功能"), 0)
    ];
  };
  var styleF1 = function () {
    var cr = function (name, off, base) {
      var fs = [];
      for (var i = 0; i < 8; i++) {
        var n = base + i;
        fs.push({ name: "MODE" + n, bit: i * 4, width: 2, desc: "模式 " + n, enums: { "0": "输入", "1": "输出 10MHz", "2": "输出 2MHz", "3": "输出 50MHz" } });
        fs.push({ name: "CNF" + n, bit: i * 4 + 2, width: 2, desc: "配置 " + n, enums: { "0": "推挽", "1": "开漏", "2": "复用推挽", "3": "复用开漏" } });
      }
      return mk(name, off, "RW", fs, 0x44444444);
    };
    return [
      cr("CRL", "0x00", 0),
      cr("CRH", "0x04", 8),
      mk("IDR", "0x08", "RO", per("IDR", 16, 1, "输入数据"), 0),
      mk("ODR", "0x0C", "RW", per("ODR", 16, 1, "输出数据"), 0),
      mk("BSRR", "0x10", "WO", per("BS", 16, 1, "置位").concat(setReset(per("BR", 16, 1, "复位"), 16)), 0),
      mk("BRR", "0x14", "WO", per("BR", 16, 1, "复位"), 0),
      mk("LCKR", "0x18", "RW", per("LCK", 16, 1, "锁定").concat([{ name: "LCKK", bit: 16, width: 1, desc: "锁定密钥" }]), 0)
    ];
  };
  var styleGd = function () {
    return [
      mk("CTL", "0x00", "RW", per("CTL", 16, 2, "引脚模式", MODE), 0x28000000),
      mk("ISTAT", "0x04", "RO", per("ISTAT", 16, 1, "输入状态"), 0),
      mk("OCTL", "0x08", "RW", per("OCTL", 16, 1, "输出控制"), 0),
      mk("BOP", "0x0C", "WO", per("BOP", 16, 1, "置位").concat(setReset(per("BC", 16, 1, "清除"), 16)), 0),
      mk("BC", "0x10", "WO", per("BC", 16, 1, "清除"), 0),
      mk("LOCK", "0x14", "RW", per("LOCK", 16, 1, "锁定"), 0)
    ];
  };
  var styleOf = function (fam) {
    if (fam === "stm32f1") return styleF1;
    if (fam === "gd32") return styleGd;
    return styleModer;
  };
  ["stm32h7", "stm32h5", "stm32g4", "stm32f4", "stm32f1", "stm32f0", "gd32"].forEach(function (fam) {
    var periphs = F[fam] && F[fam].peripherals;
    if (!periphs) return;
    var a = periphs.filter(function (x) { return x.name === "GPIOA"; })[0];
    if (!a) return;
    var baseA = parseInt(a.base, 16);
    var make = styleOf(fam);
    "ABCDEF".split("").forEach(function (ch) {
      var name = "GPIO" + ch;
      var base = "0x" + (baseA + (ch.charCodeAt(0) - 65) * 0x400).toString(16).toUpperCase();
      var exist = periphs.filter(function (x) { return x.name === name; })[0];
      if (exist) {
        exist.base = base;
        exist.regs = make();
      } else {
        periphs.push({ name: name, base: base, clockState: a.clockState || "已使能", pinned: ch === "A", regs: make() });
      }
    });
  });
})();
// ---- v4.15 外设清单按英文字母排序（A→Z，忽略大小写） ----
(function () {
  var F = window.ARM_DATA.SVD_FAMILIES;
  Object.keys(F).forEach(function (fam) {
    var list = F[fam] && F[fam].peripherals;
    if (!list || !list.length) return;
    list.sort(function (a, b) {
      var x = String(a.name).toUpperCase();
      var y = String(b.name).toUpperCase();
      return x < y ? -1 : x > y ? 1 : 0;
    });
  });
})();
