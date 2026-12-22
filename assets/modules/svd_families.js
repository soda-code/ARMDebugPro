/* 内置 SVD 器件族与基础外设寄存器模板（由 data.js 拆出） */

function mkReg(name, offset, val, reset, access, fields) {
  return { name, offset, val, reset, access: access || "RW", fields: fields || [
    { name: "EN", bit: 0, width: 1, desc: "模块使能", enums: { 0: "禁用", 1: "使能" } },
    { name: "MODE", bit: 1, width: 2, desc: "工作模式", enums: { 0: "标准", 1: "快速", 2: "复用功能" } },
    { name: "IE", bit: 4, width: 1, desc: "中断使能", enums: { 0: "已屏蔽", 1: "使能" } }
  ]};
}

export const SVD_FAMILIES = {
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
