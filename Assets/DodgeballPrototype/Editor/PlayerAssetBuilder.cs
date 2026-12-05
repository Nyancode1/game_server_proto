using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DodgeballPrototype.Editor
{
    public static class PlayerAssetBuilder
    {
        const string Model="Assets/DodgeballPrototype/Art/P90RoundHuman.fbx",Art="Assets/DodgeballPrototype/Art/";
        [MenuItem("P90/Import Player Art and Animations")]
        public static void BuildAssets()
        {
            AssetDatabase.Refresh();Directory.CreateDirectory(Art+"Materials");
            var importer=(ModelImporter)AssetImporter.GetAtPath(Model);
            importer.animationType=ModelImporterAnimationType.Generic;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation=true;importer.globalScale=1;importer.motionNodeName="Root";
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            string[] names={"RoundHuman_White"};
            Color[] colors={new Color(.916f,.916f,.916f)};
            for(int i=0;i<names.Length;i++)
            {
                string path=Art+"Materials/"+names[i]+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
                material.color=colors[i];material.SetFloat("_Smoothness",.35f);material.SetFloat("_Metallic",0);
                material.DisableKeyword("_EMISSION");
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),names[i]),material);
            }
            var definitions=importer.defaultClipAnimations.Where(c=>c.name.Split('|').Last().StartsWith("RoundHuman_")).ToArray();
            foreach(var clip in definitions)
            {
                clip.name=clip.name.Split('|').Last().Replace("RoundHuman_","");
                clip.loopTime=new[]{"Idle","Run","Sprint","Backpedal","Hold"}.Contains(clip.name);
                clip.loopPose=clip.loopTime;clip.lockRootRotation=true;clip.lockRootHeightY=true;clip.lockRootPositionXZ=true;
                clip.keepOriginalOrientation=true;clip.keepOriginalPositionY=true;clip.keepOriginalPositionXZ=true;
            }
            importer.clipAnimations=definitions;importer.SaveAndReimport();
            var clips=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToDictionary(c=>c.name);
            foreach(string name in new[]{"Idle","Run","Sprint","Backpedal","Hold","Charge","Throw","Catch","Roll","RollCatch","Punch"})
                if(!clips.ContainsKey(name))throw new System.Exception("Missing animation: "+name+" / imported: "+string.Join(", ",clips.Keys));
            string controllerPath=Art+"P90RoundHuman.controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if(!controller)controller=AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            foreach(string parameter in new[]{"Speed","CycleSpeed","Backwards","RollTime","UpperTime","CatchTime"})
                if(!controller.parameters.Any(p=>p.name==parameter))controller.AddParameter(parameter,AnimatorControllerParameterType.Float);
            var locomotion=State(controller.layers[0].stateMachine,"Locomotion");controller.layers[0].stateMachine.defaultState=locomotion;
            var move=locomotion.motion as BlendTree;
            if(!move){move=new BlendTree{name="Idle and directional run"};AssetDatabase.AddObjectToAsset(move,controller);}
            var direction=AssetDatabase.LoadAllAssetsAtPath(controllerPath).OfType<BlendTree>().FirstOrDefault(t=>t.name=="Forward and backward stride");
            if(!direction){direction=new BlendTree{name="Forward and backward stride"};AssetDatabase.AddObjectToAsset(direction,controller);}
            direction.blendType=BlendTreeType.Simple1D;direction.blendParameter="Backwards";direction.useAutomaticThresholds=false;
            // "Backwards" is the heading: 0 forward (Sprint, leaning), 1 sideways (Run), 2 backwards (Backpedal).
            direction.children=new[]{new ChildMotion{motion=clips["Sprint"],threshold=0,timeScale=1},new ChildMotion{motion=clips["Run"],threshold=1,timeScale=1},new ChildMotion{motion=clips["Backpedal"],threshold=2,timeScale=1}};
            move.blendType=BlendTreeType.Simple1D;move.blendParameter="Speed";move.useAutomaticThresholds=false;
            move.children=new[]{new ChildMotion{motion=clips["Idle"],threshold=0,timeScale=1},new ChildMotion{motion=direction,threshold=1,timeScale=1}};
            locomotion.motion=move;locomotion.speedParameter="CycleSpeed";locomotion.speedParameterActive=true;
            var roll=State(controller.layers[0].stateMachine,"Roll");roll.motion=clips["Roll"];roll.timeParameter="RollTime";roll.timeParameterActive=true;
            if(controller.layers.Length<2)controller.AddLayer("Upper Body");
            if(controller.layers.Length<3)controller.AddLayer("Roll Catch Arms");
            var layers=controller.layers;var model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            for(int layer=1;layer<=2;layer++)
            {
                string maskPath=Art+(layer==1?"RoundHumanUpperBody.mask":"RoundHumanArms.mask");
                var mask=AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
                if(!mask){mask=new AvatarMask{name=layer==1?"Upper body only":"Arms only"};AssetDatabase.CreateAsset(mask,maskPath);}
                mask.AddTransformPath(model.transform,true);
                for(int i=0;i<mask.transformCount;i++)
                {
                    string[] path=mask.GetTransformPath(i).Split('/');
                    mask.SetTransformActive(i,layer==1?path.Contains("Spine"):path.Any(n=>n=="Shoulder.L"||n=="Shoulder.R"));
                }
                layers[layer].avatarMask=mask;layers[layer].defaultWeight=0;EditorUtility.SetDirty(mask);
            }
            layers[1].stateMachine.defaultState=State(layers[1].stateMachine,"Empty");
            foreach(string name in new[]{"Hold","Charge","Throw","Catch","Punch"})
            {
                var state=State(layers[1].stateMachine,name);state.motion=clips[name];
                state.timeParameter="UpperTime";state.timeParameterActive=name!="Hold";
            }
            var catchRoll=State(layers[2].stateMachine,"RollCatch");catchRoll.motion=clips["RollCatch"];
            catchRoll.timeParameter="CatchTime";catchRoll.timeParameterActive=true;layers[2].stateMachine.defaultState=catchRoll;
            controller.layers=layers;EditorUtility.SetDirty(controller);EditorUtility.SetDirty(move);EditorUtility.SetDirty(direction);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
            instance.name="P90 Player";instance.transform.localScale=Vector3.one;
            var animator=instance.GetComponent<Animator>();if(!animator)animator=instance.AddComponent<Animator>();
            animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            instance.AddComponent<P90AvatarAnimator>();
            foreach(var child in instance.GetComponentsInChildren<Transform>())child.gameObject.layer=2;
            PrefabUtility.SaveAsPrefabAsset(instance,"Assets/DodgeballPrototype/Resources/P90Player.prefab");Object.DestroyImmediate(instance);
            // Keep the transparent trail shader referenced so the standalone build retains it.
            string trailPath="Assets/DodgeballPrototype/Resources/P90Trail.mat";
            if(!AssetDatabase.LoadAssetAtPath<Material>(trailPath))
            {
                var trail=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));trail.SetFloat("_Surface",1);
                trail.SetFloat("_Blend",0);trail.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                trail.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.One);trail.SetFloat("_ZWrite",0);
                trail.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");trail.renderQueue=3000;
                AssetDatabase.CreateAsset(trail,trailPath);
            }
            AssetDatabase.SaveAssets();Debug.Log("P90 player ready: "+clips.Count+" clips, directional locomotion and masked upper-body throws.");
        }
        static AnimatorState State(AnimatorStateMachine machine,string name)
        {return machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==name)??machine.AddState(name);}
        [MenuItem("P90/Refresh Expanded Arena")]
        public static void RefreshArena()
        {
            if(EditorSceneManager.GetActiveScene().isDirty)throw new System.Exception("Save the current scene before refreshing arena geometry.");
            EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            Directory.CreateDirectory("Temp/P90");File.Copy(PrototypeBuilder.ScenePath,"Temp/P90/P90Arena-before-art.unity",true);
            var existing=GameObject.Find("P90 Arena");if(existing)Object.DestroyImmediate(existing);
            var arena=ArenaView.Build();int index=0;
            foreach(var material in arena.GetComponentsInChildren<Renderer>().SelectMany(r=>r.sharedMaterials).Distinct().ToArray())
            {
                string path="Assets/DodgeballPrototype/Materials/ExpandedArena"+(index++)+".mat";
                var saved=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(saved)
                {
                    EditorUtility.CopySerialized(material,saved);
                    foreach(var renderer in arena.GetComponentsInChildren<Renderer>())
                    {var materials=renderer.sharedMaterials;for(int i=0;i<materials.Length;i++)if(materials[i]==material)materials[i]=saved;renderer.sharedMaterials=materials;}
                }
                else AssetDatabase.CreateAsset(material,path);
            }
            // Generated wedge meshes must be assets to survive scene saves and standalone builds.
            Directory.CreateDirectory("Assets/DodgeballPrototype/Meshes");
            foreach(var filter in arena.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=filter.sharedMesh;if(!mesh||AssetDatabase.Contains(mesh))continue;
                string path="Assets/DodgeballPrototype/Meshes/"+mesh.name+".asset";
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(saved){EditorUtility.CopySerialized(mesh,saved);filter.sharedMesh=saved;}
                else {AssetDatabase.CreateAsset(mesh,path);saved=mesh;}
                var collider=filter.GetComponent<MeshCollider>();if(collider)collider.sharedMesh=saved;
            }
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        }
        [MenuItem("P90/Validate Player Animation Layers")]
        public static void ValidateAnimationLayers()
        {
            var instance=Object.Instantiate(Resources.Load<GameObject>("P90Player"));
            try
            {
                var animator=instance.GetComponent<Animator>();animator.Rebind();
                if(!animator.avatar||!animator.avatar.isValid)throw new System.Exception("Player avatar is invalid.");
                var bones=instance.GetComponentsInChildren<Transform>();
                var thigh=bones.First(t=>t.name=="Thigh.L");var arm=bones.First(t=>t.name=="UpperArm.R");
                animator.SetFloat("CycleSpeed",1);animator.SetFloat("Speed",1);
                animator.SetLayerWeight(1,0);animator.Play("Locomotion",0,.2f);animator.Update(0);
                Quaternion runLeg=thigh.localRotation,runArm=arm.localRotation;
                animator.SetFloat("UpperTime",.2f);animator.SetLayerWeight(1,1);animator.Play("Throw",1,0);animator.Update(0);
                float legChange=Quaternion.Angle(runLeg,thigh.localRotation),armChange=Quaternion.Angle(runArm,arm.localRotation);
                if(legChange>.5f||armChange<5)throw new System.Exception("Upper mask failed: leg="+legChange+", arm="+armChange);
                var imported=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();
                foreach(string name in new[]{"Idle","Run","Sprint","Backpedal","Hold","Charge","Throw","Catch","Roll","RollCatch","Punch"})
                    if(!imported.Any(c=>c.name==name))throw new System.Exception("Missing animation: "+name);
                var meshes=instance.GetComponentsInChildren<SkinnedMeshRenderer>();var bounds=meshes[0].bounds;
                foreach(var mesh in meshes)bounds.Encapsulate(mesh.bounds);
                if(bounds.size.y<1.5f||bounds.size.y>2.2f)throw new System.Exception("Unexpected character height: "+bounds.size.y);
                Debug.Log("PASS player: "+imported.Length+" clips; moving throw preserves legs; arm change="+armChange.ToString("0.0")+"; height="+bounds.size.y.ToString("0.00"));
            }
            finally{Object.DestroyImmediate(instance);}
        }
    }
}
