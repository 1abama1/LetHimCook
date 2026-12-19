"""Original mono sound design. Run at project root before opening the Editor."""
from array import array
from math import pi, sin, exp
from pathlib import Path
from random import Random
import wave

rate = 22050
rng = Random(1950)

def tone(freq, t):
    return sin(2*pi*freq*t)

def bow(t, f):
    phase = 2*pi*f*t + .32*tone(5, t)
    return sum(sin(phase*n)/n for n in range(1, 7))*.5

def chime(t):
    return sum(tone(hz,t)*exp(-t*decay) for hz,decay in [(820,6),(1275,9),(1910,12)])*.42

def score(t):
    # Detuned partials drift against the low C pedal. Eight-second phrase.
    note = [196,207.65,196,185][int(t/2)]
    return .32*tone(65.5,t)+.43*bow(t,note)*sin(pi*(t%2)/2)**2 + .2*bow(t,197.5)

def pulse(t):
    x=t%.8
    return .8*tone(54,t)*(exp(-24*x)+.5*exp(-31*abs(x-.21))) + .22*bow(t,208)*sin(pi*x/.8)**2

def room(t):
    x = t%2
    return .22*tone(50,t)+.10*tone(100,t)+.22*tone(960+130*x,x)*exp(-19*x)+.35*rng.uniform(-1,1)*exp(-90*(t%1))

def motor(t):
    return .26*tone(67,t)+.22*tone(134,t)+(.25+.32*exp(-24*(t%.25)))*rng.uniform(-1,1)

def latch(t):
    return .4*tone(115-30*t,t)*exp(-4*t)+rng.uniform(-1,1)*(.5*exp(-28*t)+.6*exp(-40*abs(t-.45)))

def render(path, seconds, sample):
    frames=array("h")
    for i in range(int(rate*seconds)):
        t=i/rate
        window=min(1,t*150,(seconds-t)*80)
        frames.append(int(30000*window*max(-1,min(1,sample(t)))))
    with wave.open(str(path),"wb") as out:
        out.setparams((1,2,rate,0,"NONE",""))
        out.writeframes(frames.tobytes())

def skillet(path):
    # A continuous hiss under small bursts of steam and individual drops of fat.
    # Wrap every impulse over the loop boundary so the sizzle never fades away.
    random = Random(1954)
    n = 6 * rate
    noise = [random.uniform(-1, 1) for _ in range(n)]
    samples = [(.062 + .009*tone(.5, i/rate) + .004*tone(7/6, i/rate))
               * (noise[i] - .65*noise[i-2]) for i in range(n)]
    for _ in range(1150):
        start = random.randrange(n)
        hz = random.uniform(680, 6100)
        decay = random.uniform(.0015, .014)
        strength = .025 + .26*random.random()**4
        for i in range(int(6*decay*rate)):
            t = i/rate
            ring = sin(2*pi*hz*t*(1 + .05*t/decay))
            samples[(start+i) % n] += strength * exp(-t/decay) * (.57*ring + .43*random.uniform(-1, 1))
    rms = (sum(x*x for x in samples)/n)**.5
    gain = min(.063/rms, .94/max(map(abs, samples)))
    frames = array("h", (round(32767*gain*x) for x in samples))
    with wave.open(str(path), "wb") as out:
        out.setparams((1, 2, rate, 0, "NONE", ""))
        out.writeframes(frames.tobytes())

if __name__ == "__main__":
    skillet(Path("Assets/Audio/Skillet.wav"))
    for name,length,fn in [("MUS_Tension",8,score),("MUS_Critical",8,pulse),("SFX_Cellar",8,room),
                           ("SFX_Freezer",.8,latch),("SFX_Grinder",2,motor),("SFX_Till",1,chime)]:
        render(Path("Assets/Audio")/(name+".wav"),length,fn)
