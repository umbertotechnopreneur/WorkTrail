"""Build the WiX tree for a per-user app from its Windows publish directory."""

from pathlib import Path
import hashlib
import uuid
import xml.etree.ElementTree as ET

WIX = "http://wixtoolset.org/schemas/v4/wxs"


def identity(prefix, value):
    """Keep WiX identifiers stable across rebuilds of the same relative path."""
    return prefix + hashlib.sha256(value.encode()).hexdigest()[:24]


def child(parent, tag, **attrs):
    return ET.SubElement(parent, "{" + WIX + "}" + tag, attrs)


def new_package(name, version, namespace, minimum_build, requirement, description):
    """Create the per-user MSI header and shared installation directories."""
    ET.register_namespace("", WIX)
    root = ET.Element("{"+WIX+"}Wix")
    package = child(root, "Package", Name=name, Manufacturer="VibeWare",
                    Version=version, Language="1033", UpgradeCode=str(namespace), Scope="perUser",
                    InstallerVersion="500", Compressed="yes")
    child(package, "MajorUpgrade", DowngradeErrorMessage=f"A newer version of {name} is installed.")
    child(package, "MediaTemplate", EmbedCab="yes", CompressionLevel="medium")
    # Windows Installer's legacy WindowsBuild value can report 9600 on modern Windows.
    # AppSearch reads the actual build from the native registry view before LaunchConditions.
    os_build = child(package, "Property", Id="WIDGET_OS_BUILD", Secure="yes")
    child(os_build, "RegistrySearch", Id="ReadActualWindowsBuild", Root="HKLM",
          Key="SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", Name="CurrentBuildNumber",
          Type="raw", Bitness="always64")
    child(package, "Launch", Condition=f"Installed OR (VersionNT64 AND WIDGET_OS_BUILD >= {minimum_build})",
          Message=requirement)
    child(package, "Property", Id="ARPCOMMENTS", Value=description)
    child(package, "Property", Id="ARPNOMODIFY", Value="1")
    local = child(package, "StandardDirectory", Id="LocalAppDataFolder")
    programs = child(local, "Directory", Id="UserPrograms", Name="Programs")
    menu = child(package, "StandardDirectory", Id="ProgramMenuFolder")
    return root, package, programs, menu


def add_product(package, programs, menu, payload, *, name, namespace, executable, registry,
                app_id):
    """Keep component GUIDs, registry keys and shortcut IDs stable across upgrades."""
    icon_id = "AppIcon"
    folder = "INSTALLFOLDER"
    child(package, "Icon", Id=icon_id, SourceFile=str(payload / executable))
    install = child(programs, "Directory", Id=folder, Name=name)
    dirs = {".": install}
    files = sorted(p for p in payload.rglob("*") if p.is_file() and p.suffix.lower() != ".pdb")
    component_ids = []
    exe_file = None
    for file in files:
        relative = file.relative_to(payload).as_posix()
        parent = file.relative_to(payload).parent
        cumulative = Path()
        for part in parent.parts:
            ancestor = cumulative.as_posix()
            cumulative /= part
            key = cumulative.as_posix()
            if key not in dirs:
                dirs[key] = child(dirs[ancestor], "Directory", Id=identity("D", key), Name=part)
        key = identity("C", relative)
        comp_id = key
        comp = child(dirs[parent.as_posix()], "Component", Id=comp_id,
                     Guid=str(uuid.uuid5(namespace, relative)), Bitness="always64")
        file_id = identity("F", relative)
        child(comp, "File", Id=file_id, Source=str(file), Name=file.name, KeyPath="no")
        child(comp, "RegistryValue", Root="HKCU", Key=registry + r"\Components",
              Name=key, Type="integer", Value="1", KeyPath="yes")
        component_ids.append(comp_id)
        if relative == executable:
            exe_file = file_id
    if not exe_file:
        raise ValueError("Current Windows executable is missing")
    for key, directory in dirs.items():
        registry_name = identity("R", key)
        comp_id = registry_name
        comp = child(directory, "Component", Id=comp_id, Guid=str(uuid.uuid5(namespace, "directory:"+key)), Bitness="always64")
        child(comp, "RemoveFolder", Id=identity("Remove", key), On="uninstall")
        child(comp, "RegistryValue", Root="HKCU", Key=registry + r"\Directories",
              Name=registry_name, Type="integer", Value="1", KeyPath="yes")
        component_ids.append(comp_id)
    shortcut_component = "MenuShortcut"
    comp = child(menu, "Component", Id=shortcut_component, Guid=str(uuid.uuid5(namespace, "menu-shortcut")), Bitness="always64")
    shortcut = child(comp, "Shortcut", Id="StartMenuShortcut", Name=name, Target="[#"+exe_file+"]",
          WorkingDirectory=folder, Icon=icon_id, Advertise="no")
    child(shortcut, "ShortcutProperty", Key="System.AppUserModel.ID", Value=app_id)
    child(comp, "RegistryValue", Root="HKCU", Key=registry,
          Name="StartMenuShortcut", Type="integer", Value="1", KeyPath="yes")
    component_ids.append(shortcut_component)
    feature = child(package, "Feature", Id="Application", Title=name, Level="1", AllowAbsent="no")
    for component_id in component_ids:
        child(feature, "ComponentRef", Id=component_id)


def app_tree(payload, *, name, version, namespace, executable, registry, app_id,
             minimum_build, requirement, description):
    """Return a WiX application package before adding the CLI path or runtime dialog."""
    root, package, programs, menu = new_package(name, version, namespace, minimum_build, requirement, description)
    add_product(package, programs, menu, payload, name=name, namespace=namespace,
                executable=executable, registry=registry, app_id=app_id)
    child(package, "Property", Id="ARPPRODUCTICON", Value="AppIcon")
    return ET.ElementTree(root)
