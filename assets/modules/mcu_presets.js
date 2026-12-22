/* 内置芯片选型目录与器件族匹配规则（由 data.js 拆出） */

export const DEVICE_CATALOG = [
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
