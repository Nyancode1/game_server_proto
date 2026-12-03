import bpy, math
from mathutils import Vector
review=bpy.data.scenes.get('Fox_Orthographic_Review')
if not review:
    review=bpy.data.scenes.new('Fox_Orthographic_Review')
    source=bpy.data.collections['Fox_Character']
    for x,angle,label in [(-2.25,0,'FRONT'),(-.75,90,'LEFT'),(.75,-90,'RIGHT'),(2.25,180,'BACK')]:
        o=bpy.data.objects.new('Review '+label,None);o.instance_type='COLLECTION';o.instance_collection=source;o.location=(x,0,0);o.rotation_euler.z=math.radians(angle);review.collection.objects.link(o)
        data=bpy.data.curves.new(label,'FONT');data.body=label;data.align_x='CENTER';data.size=.13
        text=bpy.data.objects.new(label,data);review.collection.objects.link(text);text.location=(x,-.3,-.20);text.rotation_euler.x=math.pi/2
        mat=bpy.data.materials.get('Review label') or bpy.data.materials.new('Review label');mat.use_nodes=True;mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.055,.025,.015,1);text.data.materials.append(mat)
    for name,loc,power,size in [('Review key',(-3,-4,6),750,7),('Review fill',(3,-3,4),400,6)]:
        data=bpy.data.lights.new(name,'AREA');data.energy=power;data.size=size;o=bpy.data.objects.new(name,data);review.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
    camdata=bpy.data.cameras.new('Orthographic comparison');cam=bpy.data.objects.new('Orthographic comparison',camdata);review.collection.objects.link(cam);cam.location=(0,-10,1);cam.rotation_euler=(Vector((0,0,1))-cam.location).to_track_quat('-Z','Y').to_euler();camdata.type='ORTHO';camdata.ortho_scale=6.7;review.camera=cam
bpy.context.window.scene=review
review.render.engine='CYCLES';review.cycles.samples=24;review.render.resolution_x=2200;review.render.resolution_y=1000;review.render.resolution_percentage=100
review.view_settings.view_transform='Standard';review.view_settings.look='None';review.view_settings.exposure=-.35
review.world=bpy.data.worlds.new('Orthographic neutral');review.world.use_nodes=True
nodes=review.world.node_tree.nodes;links=review.world.node_tree.links
base=nodes.get('Background');base.inputs[0].default_value=(.55,.55,.55,1);base.inputs[1].default_value=.5
back=nodes.new('ShaderNodeBackground');back.inputs[0].default_value=(1,.94,.83,1);back.inputs[1].default_value=1.25
path=nodes.new('ShaderNodeLightPath');mix=nodes.new('ShaderNodeMixShader');links.new(path.outputs['Is Camera Ray'],mix.inputs[0]);links.new(base.outputs[0],mix.inputs[1]);links.new(back.outputs[0],mix.inputs[2]);links.new(mix.outputs[0],nodes.get('World Output').inputs['Surface'])
review.render.image_settings.file_format='PNG';review.render.filepath=r'C:\Dev\Unity\Unity Projects\game_server_proto\ArtSource\Blender\P90Fox-orthographic.png';review.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=r'C:\Dev\Unity\Unity Projects\game_server_proto\ArtSource\Blender\P90Fox.blend')
result={'review_scene':review.name,'views':4}
