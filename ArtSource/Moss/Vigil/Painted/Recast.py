"""Keep the narrated film's picture and dialogue cues. Replace the daughter's two calls."""
from pathlib import Path
import subprocess
import sys

here=Path(__file__).resolve().parent
root=here.parents[3]
review=root/'AssetReview/Moss'
source=review/'KingsGriefNarrated.mp4'
if not source.exists():
    raise SystemExit('Render the narrated version first with Render.cmd narrated.')
for program in (here.parent/'Mix.py',here/'Narration.py'):
    subprocess.run([sys.executable,str(program),'--recast'],check=True)
text=(here/'KingsGriefNarrated.en.srt').read_text(encoding='utf-8')
# The words come a little later now. The second call still starts 12.14 s after the first.
text=text.replace('09,150 --> 00:00:11,684','09,580 --> 00:00:11,532')
text=text.replace('21,290 --> 00:00:23,824','21,720 --> 00:00:23,672')
cc=review/'KingsGriefRecast.en.srt'
cc.write_text(text,encoding='utf-8')
subprocess.run(['ffmpeg','-nostdin','-v','error','-y','-i',str(source),
                '-i',str(root/'Logs/PaintedVigil/Recast.wav'),'-i',str(cc),
                '-map','0:v:0','-map','1:a:0','-map','2:s:0','-c:v','copy',
                '-c:a','aac','-b:a','256k','-c:s','mov_text','-metadata:s:s:0','language=eng',
                '-metadata:s:s:0','title=English SDH','-disposition:s:0','0',
                '-metadata','title=Forgotten — The King’s Grief','-movflags','+faststart',
                '-t','26',str(review/'KingsGriefRecast.mp4')],check=True)

