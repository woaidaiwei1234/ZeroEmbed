// Optional instruction-level check. Requires avr8js 0.21.2. Feed the raw Uno
// application image only, with no bootloader. No hardware or network connection.
const fs = require('node:fs');
const assert = require('node:assert/strict');
const { CPU, AVRTimer, AVRUSART, timer0Config, usart0Config, avrInstruction } = require('avr8js');
const image = fs.readFileSync(process.argv[2]);
assert.ok(image.length > 0 && image.length <= 32256);
const flash = new Uint16Array(16384);
for (let i = 0; i < image.length; i++) flash[i >> 1] |= image[i] << ((i & 1) * 8);
const cpu = new CPU(flash, 2048);
new AVRTimer(cpu, timer0Config);
const serial = new AVRUSART(cpu, usart0Config, 16000000);
const tx = [];
serial.onByteTransmit = b => tx.push(b);
function advance(ms) {
    const end = cpu.cycles + ms * 16000;
    while (cpu.cycles < end) {
        avrInstruction(cpu);
        cpu.tick();
    }
}
function read() { return Buffer.from(tx.splice(0)); }
function send(bytes) {
    for (const byte of Buffer.from(bytes)) {
        assert.equal(serial.writeByte(byte), true);
        advance(0.13);
    }
    advance(5);
    return read();
}
advance(105);
const first = read().toString();
assert.equal(serial.bitsPerChar, 8);
assert.equal(serial.stopBits, 1);
assert.equal(serial.parityEnabled, false);
assert.ok(Math.abs(serial.baudRate - 115200) < 3500);
assert.match(first, /^2,25,0\n4,25,1\n$/);
assert.equal(send('STOP\r\n').toString(), 'OK STOP\n');
advance(90);
assert.equal(read().length, 0);
assert.equal(send('PING\nINFO\n').toString(), 'PONG\nZeroEmbed 1.0\n');
assert.equal(send('RATE 80\n').toString(), 'OK RATE\n');
assert.equal(send(Buffer.from('010300030002340b', 'hex')).toString('hex'), '01030400500000fa22');
assert.equal(send(Buffer.from('01030003000234ff', 'hex')).length, 0);
assert.equal(send('START\n').toString(), 'OK START\n');
advance(190);
assert.match(read().toString(), /^(\d+,25,\d+\n){2,3}$/);
console.log('Arduino Uno emulation passed: Timer0, USART, CSV, STOP/START, PING/INFO, RATE and RTU');
