"""Regression tests for direct dependencies, independent of transitive resolution."""
from copy import deepcopy
from pathlib import Path
import runpy
import unittest

CHECK = runpy.run_path(str(Path(__file__).with_name("check-package-consumer.py")))


class PackageTests(unittest.TestCase):
    def test_core_has_no_dependencies(self):
        package = {
            "version": "1.0.0",
            "packageDependencies": {target: [] for target in CHECK["FRAMEWORKS"]},
            "frameworkReferences": {},
        }
        check = CHECK["check_direct_dependencies"]
        check("Incursa.OpenAI.Sites", package)
        package["packageDependencies"]["net8.0"].append({"id": "Unexpected", "version": "1"})
        with self.assertRaises(ValueError):
            check("Incursa.OpenAI.Sites", package)

    def test_aspnetcore_dependency_drift(self):
        package_id = "Incursa.OpenAI.Sites.AspNetCore"
        package = {
            "version": "1.0.0",
            "packageDependencies": {
                target: [{"id": "Incursa.OpenAI.Sites", "version": "1.0.0"}] for target in CHECK["FRAMEWORKS"]
            },
            "frameworkReferences": {target: ["Microsoft.AspNetCore.App"] for target in CHECK["FRAMEWORKS"]},
        }
        check = CHECK["check_direct_dependencies"]
        check(package_id, package)
        for mutate in (
            lambda p: p["packageDependencies"]["net8.0"][0].update(version="0.9.9"),
            lambda p: p["packageDependencies"]["net8.0"].pop(),
            lambda p: p["packageDependencies"]["net10.0"].append({"id": "Unexpected", "version": "1"}),
            lambda p: p["frameworkReferences"].pop("net8.0"),
            lambda p: p["packageDependencies"].pop("net10.0"),
        ):
            changed = deepcopy(package)
            mutate(changed)
            with self.assertRaises(ValueError):
                check(package_id, changed)
