# Разовая правка готовой программы съёмки: команды hide/show убирают и возвращают не сам узел, а его тень
# (улетающая крышка не должна класть тень на стену). Меняется имя вызываемого свойства Renderer в Assembly-CSharp.dll.
import sys
p=sys.argv[1]+'/ADMFilm_Data/Managed/Assembly-CSharp.dll'; d=open(sys.argv[2] if len(sys.argv)>2 else p,'rb').read()
a=b'set_forceRenderingOff\0'; b=b'set_castShadows\0'; assert d.count(a)==1
open(p,'wb').write(d.replace(a,b+b'\0'*(len(a)-len(b))))
# Команда off в той же правленой программе: Renderer.enabled = false вместо forceRenderingOff = true
d=open(p,'rb').read(); a=bytes.fromhex('9a176f3d01000a'); assert d.count(a)==1
open(p,'wb').write(d.replace(a,bytes.fromhex('9a166fcf01000a')))
