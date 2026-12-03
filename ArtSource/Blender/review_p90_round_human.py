import bpy,math
from mathutils import Vector
review=bpy.data.scenes.get('RoundHuman_Orthographic_Review')
if not review:
    review=bpy.data.scenes.new('RoundHuman_Orthographic_Review')
    source=bpy.data.collections['RoundHuman_Character']
    for x,angle,label in [(-1.6,0,'FRONT'),(0,90,'LEFT'),(1.6,-90,'RIGHT')]:
        obj=bpy.data.objects.new('Round review '+label,None);obj.instance_type='COLLECTION';obj.instance_collection=source
        obj.location=(x,0,0);obj.rotation_euler.z=math.radians(angle);review.collection.objects.link(obj)
        data=bpy.data.curves.new('Round '+label,'FONT');data.body=label;data.align_x='CENTER';data.size=.105
        obj=bpy.data.objects.new('Round label '+label,data);review.collection.objects.link(obj);obj.location=(x,-.1,-.16);obj.rotation_euler.x=math.pi/2
        material=bpy.data.materials.get('Round review label') or bpy.data.materials.new('Round review label');material.diffuse_color=(.08,.08,.08,1);obj.data.materials.append(material)
    for name,loc,power,size in [('Key',(-3,-4,5),600,7),('Fill',(3,-2,3),220,6)]:
        data=bpy.data.lights.new('Round review '+name,'AREA');data.energy=power;data.size=size
        obj=bpy.data.objects.new(data.name,data);review.collection.objects.link(obj);obj.location=loc;obj.rotation_euler=(Vector((0,0,1))-obj.location).to_track_quat('-Z','Y').to_euler()
    data=bpy.data.cameras.new('Round orthographic');cam=bpy.data.objects.new(data.name,data);review.collection.objects.link(cam)
    cam.location=(0,-10,.85);cam.rotation_euler=(Vector((0,0,.85))-cam.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=5.0;review.camera=cam
bpy.context.window.scene=review;review.frame_set(1)
material=bpy.data.materials['Round review label'];material.use_nodes=True;material.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.04,.04,.04,1)
review.render.engine='CYCLES';review.cycles.samples=24;review.render.resolution_x=1800;review.render.resolution_y=950;review.render.resolution_percentage=100
review.view_settings.view_transform='Standard';review.view_settings.look='None';review.view_settings.exposure=-.5
review.world=bpy.data.worlds.new('Round neutral');review.world.use_nodes=True
nodes=review.world.node_tree.nodes;links=review.world.node_tree.links;base=nodes.get('Background');base.inputs[0].default_value=(.5,.5,.5,1);base.inputs[1].default_value=.5
back=nodes.new('ShaderNodeBackground');back.inputs[0].default_value=(.56,.58,.61,1);back.inputs[1].default_value=1
path=nodes.new('ShaderNodeLightPath');mix=nodes.new('ShaderNodeMixShader');links.new(path.outputs['Is Camera Ray'],mix.inputs[0]);links.new(base.outputs[0],mix.inputs[1]);links.new(back.outputs[0],mix.inputs[2]);links.new(mix.outputs[0],nodes.get('World Output').inputs['Surface'])
review.render.image_settings.file_format='PNG';review.render.filepath=r'C:\Dev\Unity\Unity Projects\game_server_proto\ArtSource\Blender\P90RoundHuman-orthographic.png'
bpy.ops.wm.save_as_mainfile(filepath=r'C:\Dev\Unity\Unity Projects\game_server_proto\ArtSource\Blender\P90RoundHuman.blend')
result={'scene':review.name,'views':['FRONT','LEFT','RIGHT']}
